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
                StoreClrHeader(header);
                ReadMetadata(header.MetaData);
            }

            private void StoreClrHeader(IMAGE_COR20_HEADER header) => info.CLRInfo = CreateClrInfo(header, info.NtHeaders.FileHeader.Machine);

            private void ReadMetadata(IMAGE_DATA_DIRECTORY directory) => ReadMetadata(image.MapDirectory(directory), directory.Size);

            private void ReadMetadata(PEFileRange range, uint size)
            {
                if (size is > 0 and <= MaxMetadataBytes && range.Length == size)
                    CollectPublicTypes(image.ReadBytes(range.Offset, (int)size), info.ExportFunctions);
            }
        }

        private static CLRInfo CreateClrInfo(IMAGE_COR20_HEADER header, ushort machine) => SetDirectoryFlags(header, new()
        {
            MajorRuntimeVersion = header.MajorRuntimeVersion, MinorRuntimeVersion = header.MinorRuntimeVersion,
            Flags = header.Flags, EntryPointTokenOrRva = header.EntryPointTokenOrRva, PEMachineType = machine,
        });

        private static CLRInfo SetDirectoryFlags(IMAGE_COR20_HEADER header, CLRInfo info)
            => ApplyDirectoryFlags(info, HasDirectory(header.MetaData), HasDirectory(header.Resources), HasDirectory(header.StrongNameSignature));

        private static CLRInfo ApplyDirectoryFlags(CLRInfo info, bool metadata, bool resources, bool signature)
        {
            SetDirectoryFlags(info, metadata, resources, signature);
            return info;
        }

        private static void SetDirectoryFlags(CLRInfo info, bool metadata, bool resources, bool signature)
            => (info.HasMetaData, info.HasResources, info.HasStrongNameSignature) = (metadata, resources, signature);

        private static bool HasDirectory(IMAGE_DATA_DIRECTORY directory) => directory.VirtualAddress != 0 && directory.Size != 0;

        private static void CollectPublicTypes(byte[] bytes, List<ExportFunctionInfo> exports)
        {
            using var provider = OpenMetadata(bytes);
            AppendPublicTypes(exports, provider);
        }

        private static MetadataReaderProvider OpenMetadata(byte[] bytes)
            => MetadataReaderProvider.FromMetadataImage(ImmutableCollectionsMarshal.AsImmutableArray(bytes));

        private static IEnumerable<ExportFunctionInfo> ReadPublicTypes(MetadataReader reader)
            => PublicTypeCandidates(reader).OfType<ExportFunctionInfo>();

        private static void AppendPublicTypes(List<ExportFunctionInfo> exports, MetadataReaderProvider provider)
            => AppendPublicTypes(exports, provider.GetMetadataReader(MetadataReaderOptions.None));

        private static void AppendPublicTypes(List<ExportFunctionInfo> exports, MetadataReader reader)
            => exports.AddRange(ReadPublicTypes(reader).ToArray());

        private static IEnumerable<ExportFunctionInfo?> PublicTypeCandidates(MetadataReader reader)
            => LimitedTypeHandles(reader).Select(TypeExportFactory(reader));

        private static Func<TypeDefinitionHandle, ExportFunctionInfo?> TypeExportFactory(MetadataReader reader)
            => handle => MakeTypeExport(reader, handle);

        private static IEnumerable<TypeDefinitionHandle> LimitedTypeHandles(MetadataReader reader)
            => reader.TypeDefinitions.Take(PEConstants.MaxExportEntries);

        private static ExportFunctionInfo? MakeTypeExport(MetadataReader reader, TypeDefinitionHandle handle)
            => MakeTypeExport(handle, PublicName(reader, handle, MaxNestedTypeDepth));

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
