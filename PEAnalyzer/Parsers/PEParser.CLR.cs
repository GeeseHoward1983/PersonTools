using PersonalTools.PEAnalyzer.Models;
using System.Collections.Immutable;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEParserCLR
    {
        // 使用 MetadataReader 读取元数据，限制一次分配的体积与展示的类型数。
        private const int MaxMetadataBytes = 64 * 1024 * 1024;
        private const int MaxNestedTypeDepth = 128;

        internal static void ParseCLRHeaderInfo(FileStream fs, BinaryReader reader, PEInfo info)
            => new ClrDirectoryReader(new PEImageReader(reader, info), info).ReadClrDirectory();

        private sealed class ClrDirectoryReader(PEImageReader image, PEInfo info)
        {
            internal void ReadClrDirectory() => ReadClrHeader(image.MapDirectory(image.Directory(PEConstants.DirectoryClrHeader)));

            private void ReadClrHeader(PEFileRange range)
            {
                if (range.GetOffset(PEConstants.Cor20HeaderMinSize) >= 0)
                    ReadClrHeader(range, image.ReadStruct<IMAGE_COR20_HEADER>(range.Offset));
            }

            private void ReadClrHeader(PEFileRange range, IMAGE_COR20_HEADER header)
            {
                if (header.cb >= PEConstants.Cor20HeaderMinSize && header.cb <= range.Length)
                    ApplyClrHeader(header);
            }

            private void ApplyClrHeader(IMAGE_COR20_HEADER header)
            {
                info.CLRInfo = CreateClrInfo(header, info.NtHeaders.FileHeader.Machine);
                ReadMetadata(image.MapDirectory(header.MetaData), header.MetaData.Size);
            }

            private void ReadMetadata(PEFileRange range, uint size)
            {
                if (size is > 0 and <= MaxMetadataBytes && range.Length == size)
                    CollectPublicTypes(image.ReadBytes(range.Offset, (int)size), info.ExportFunctions);
            }
        }

        private static CLRInfo CreateClrInfo(IMAGE_COR20_HEADER header, ushort machine) => new()
        {
            MajorRuntimeVersion = header.MajorRuntimeVersion, MinorRuntimeVersion = header.MinorRuntimeVersion,
            Flags = header.Flags, EntryPointTokenOrRva = header.EntryPointTokenOrRva, PEMachineType = machine,
            HasMetaData = HasDirectory(header.MetaData), HasResources = HasDirectory(header.Resources), HasStrongNameSignature = HasDirectory(header.StrongNameSignature),
            IsILonly = HasFlag(header, CorFlags.ILOnly), Is32BitRequired = HasFlag(header, CorFlags.Requires32Bit),
            Is32BitPreferred = HasFlag(header, CorFlags.Prefers32Bit), IsStrongNameSigned = HasFlag(header, CorFlags.StrongNameSigned),
        };

        private static bool HasDirectory(IMAGE_DATA_DIRECTORY directory) => directory.VirtualAddress != 0 && directory.Size != 0;
        private static bool HasFlag(IMAGE_COR20_HEADER header, CorFlags flag) => ((CorFlags)header.Flags & flag) != 0;

        private static void CollectPublicTypes(byte[] bytes, List<ExportFunctionInfo> exports)
        {
            using var provider = MetadataReaderProvider.FromMetadataImage(ImmutableCollectionsMarshal.AsImmutableArray(bytes));
            exports.AddRange(ReadPublicTypes(provider.GetMetadataReader(MetadataReaderOptions.None)).ToArray());
        }

        private static IEnumerable<ExportFunctionInfo> ReadPublicTypes(MetadataReader reader)
            => reader.TypeDefinitions.Take(PEConstants.MaxExportEntries).Select(handle => MakeTypeExport(handle, PublicName(reader, handle, MaxNestedTypeDepth)))
                .OfType<ExportFunctionInfo>();

        private static ExportFunctionInfo? MakeTypeExport(TypeDefinitionHandle handle, string? name)
            => string.IsNullOrEmpty(name) ? null : new() { Name = name, Ordinal = MetadataTokens.GetRowNumber(handle) - 1 };

        private static string? PublicName(MetadataReader reader, TypeDefinitionHandle handle, int remainingDepth)
            => handle.IsNil || remainingDepth == 0 ? null : PublicName(reader, reader.GetTypeDefinition(handle), remainingDepth);

        private static string? PublicName(MetadataReader reader, TypeDefinition type, int remainingDepth)
            => (type.Attributes & TypeAttributes.VisibilityMask) switch
            {
                TypeAttributes.Public => Qualify(reader.GetString(type.Namespace), reader.GetString(type.Name)),
                TypeAttributes.NestedPublic => NestedName(reader, type, remainingDepth),
                _ => null,
            };

        private static string? NestedName(MetadataReader reader, TypeDefinition type, int remainingDepth)
            => PublicName(reader, type.GetDeclaringType(), remainingDepth - 1) is { } parent ? $"{parent}+{reader.GetString(type.Name)}" : null;

        private static string Qualify(string ns, string name) => ns.Length == 0 ? name : $"{ns}.{name}";
    }
}
