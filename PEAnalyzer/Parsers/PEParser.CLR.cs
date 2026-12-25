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
            internal void ReadClrDirectory()
            {
                BeginMetadata();
                if (IsDeclared) ReadHeader();
            }

            private void BeginMetadata() => image.Begin(info.Managed, PEConstants.DirectoryClrHeader);
            private bool IsDeclared => info.Managed.State != DirectoryState.Absent;

            private void ReadHeader()
            {
                ReadClrHeader(HeaderRange);
                CheckHeader();
            }

            private PEFileRange HeaderRange => image.MapDirectory(image.Directory(PEConstants.DirectoryClrHeader));
            private void CheckHeader()
            {
                if (info.CLRInfo is null) info.Managed.Warn("CLR 头无效");
            }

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
                    CollectPublicTypes(image.ReadBytes(range.Offset, (int)size), info);
                else info.Managed.Warn("元数据范围无效或超限");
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

        private static void CollectPublicTypes(byte[] bytes, PEInfo info)
        {
            using var provider = OpenMetadata(bytes);
            AppendPublicTypes(info, provider);
        }

        private static MetadataReaderProvider OpenMetadata(byte[] bytes)
            => MetadataReaderProvider.FromMetadataImage(ImmutableCollectionsMarshal.AsImmutableArray(bytes));

        private static IEnumerable<ManagedPublicType> ReadPublicTypes(MetadataReader reader)
            => PublicTypeCandidates(reader).OfType<ManagedPublicType>();

        private static void AppendPublicTypes(PEInfo info, MetadataReaderProvider provider)
            => AppendPublicTypes(info, provider.GetMetadataReader(MetadataReaderOptions.None));

        private static void AppendPublicTypes(PEInfo info, MetadataReader reader)
        {
            CollectTypes(info, reader);
            ReportMetadata(info, reader);
        }

        private static void CollectTypes(PEInfo info, MetadataReader reader) => info.ManagedPublicTypes.AddRange(ReadPublicTypes(reader).ToArray());

        private static void ReportMetadata(PEInfo info, MetadataReader reader)
        {
            CountPublicTypes(info);
            CheckCount(info.Managed, DefinitionCount(reader));
        }

        private static void CountPublicTypes(PEInfo info) => info.Managed.RecordCount(info.ManagedPublicTypes.Count);
        private static int DefinitionCount(MetadataReader reader) => reader.TypeDefinitions.Count;
        private static void CheckCount(DirectoryReport report, int count)
        {
            if (count > PEConstants.MaxExportEntries) report.LimitReached("类型定义超过读取上限");
        }

        private static IEnumerable<ManagedPublicType?> PublicTypeCandidates(MetadataReader reader)
            => LimitedTypeHandles(reader).Select(PublicTypeFactory(reader));

        private static Func<TypeDefinitionHandle, ManagedPublicType?> PublicTypeFactory(MetadataReader reader)
            => handle => ReadType(reader, handle);

        private static ManagedPublicType? ReadType(MetadataReader reader, TypeDefinitionHandle handle)
        {
            Utils.BackgroundWork.CheckCancellation();
            return MakePublicType(reader, handle);
        }

        private static IEnumerable<TypeDefinitionHandle> LimitedTypeHandles(MetadataReader reader)
            => reader.TypeDefinitions.Take(PEConstants.MaxExportEntries);

        private static ManagedPublicType? MakePublicType(MetadataReader reader, TypeDefinitionHandle handle)
            => MakePublicType(handle, PublicName(reader, handle, MaxNestedTypeDepth));

        private static ManagedPublicType? MakePublicType(TypeDefinitionHandle handle, string? name)
            => string.IsNullOrEmpty(name) ? null : CreatePublicType(name, handle);

        private static ManagedPublicType CreatePublicType(string name, TypeDefinitionHandle handle)
            => new(name, MetadataTokens.GetToken(handle));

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
            => DeclaringName(reader, type, remainingDepth) is { } parent ? NestedTypeName(reader, type, parent) : null;

        private static string? DeclaringName(MetadataReader reader, TypeDefinition type, int remainingDepth)
            => PublicName(reader, type.GetDeclaringType(), remainingDepth - 1);

        private static string NestedTypeName(MetadataReader reader, TypeDefinition type, string parent)
            => $"{parent}+{reader.GetString(type.Name)}";

        private static string Qualify(string ns, string name) => ns.Length == 0 ? name : $"{ns}.{name}";
    }
}
