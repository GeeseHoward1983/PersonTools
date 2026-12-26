using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using PersonalTools.ConstString;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFProgramHeaderInfo
    {
        internal static string GetProgramHeaderType(uint type, ushort machine) =>
            ELFLabels.ProcessorSpecific(type) && machine != (ushort)EMachine.EM_ARM
                ? ELFLabels.Segment(type, (EMachine)machine) : GetProgramHeaderType(type);

        public static string GetProgramHeaderType(uint type) => ELFParserUtils.GetTypeName(typeof(ProgramHeaderType), type, "");

        public static string GetProgramHeaderFlags(uint flags) => string.Concat(ReadFlag(flags), WriteFlag(flags), ExecuteFlag(flags));
        private static string ReadFlag(uint flags) => HasFlag(flags, ProgramHeaderFlags.PF_R) ? "R" : "";
        private static string WriteFlag(uint flags) => HasFlag(flags, ProgramHeaderFlags.PF_W) ? "W" : "";
        private static string ExecuteFlag(uint flags) => HasFlag(flags, ProgramHeaderFlags.PF_X) ? "E" : "";
        private static bool HasFlag(uint flags, ProgramHeaderFlags flag) => (flags & (uint)flag) != 0;

        internal static void ReadProgramHeaders(ELFParser parser)
        {
            ELFTableLayout table = Layout(parser);
            StorePrograms(parser, table);
        }

        private static void StorePrograms(ELFParser parser, ELFTableLayout table) => parser.ProgramHeaders = ReadTable(parser, table);
        private static List<ELFProgramHeader> ReadTable(ELFParser parser, ELFTableLayout table) => table.Read(new TableReader(parser, table).Read);

        private sealed record TableReader(ELFParser Parser, ELFTableLayout Table)
        {
            internal ELFProgramHeader Read(int index) => ReadEntry(Parser, Table, index);
        }

        private static ELFTableLayout Layout(ELFParser parser) =>
            ELFTableLayout.Create(parser.FileData, parser.Header.E_phoff, parser.Header.E_phentsize, ProgramCount(parser), RecordSize(parser));

        internal static uint ProgramCount(ELFParser parser) => parser.Header.E_phnum == 0xffff ? parser.SectionZero.sh_info : parser.Header.E_phnum;
        private static int RecordSize(ELFParser parser) => parser.Is64Bit ? ELFConstants.ProgramHeaderSize64 : ELFConstants.ProgramHeaderSize32;

        private static ELFProgramHeader ReadEntry(ELFParser parser, ELFTableLayout table, int index) =>
            ReadProgram(new ELFRecordReader(table.Entry(parser.FileData, index), parser.Header), parser.Is64Bit);

        private static ELFProgramHeader ReadProgram(ELFRecordReader reader, bool wide) => wide ? Read64(reader) : Read32(reader);
        private static ELFProgramHeader Read64(ELFRecordReader reader) => Read64(ref reader, reader.UInt32(), reader.UInt32());
        private static ELFProgramHeader Read64(ref ELFRecordReader reader, uint type, uint flags) =>
            new(type, reader.Word(), reader.Word(), reader.Word(), reader.Word(), reader.Word(), flags, reader.Word());

        private static ELFProgramHeader Read32(ELFRecordReader reader) =>
            new(reader.UInt32(), reader.Word(), reader.Word(), reader.Word(), reader.Word(), reader.Word(), reader.UInt32(), reader.Word());
    }
}
