using PersonalTools.ELFAnalyzer.Core;
using PersonalTools.ELFAnalyzer.Presentation;
using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.ELFAnalyzer.UIHelper;
using PersonalTools.Enums;
using Analyzer = PersonalTools.ELFAnalyzer.ELFAnalyzer;

namespace PersonalTools.UserControls;

// All formatting finishes before this snapshot is used to update the UI.
internal sealed class ElfDisplayData(Analyzer analyzer)
{
    public static ElfDisplayData Read(string path) => new(new Analyzer(path));

    public string HeaderInfo { get; } = ELFHeaderHelper.GetFormattedELFHeaderInfo(analyzer.Parser);
    public string Interpreter { get; } = ProgramHeaderHelper.GetInterpreterInfo(analyzer.Parser);
    public List<ProgramHeaderInfo> ProgramHeaders { get; } = ProgramHeaderHelper.GetProgramHeaderInfoList(analyzer.Parser);
    public List<ELFSectionHeaderInfo> SectionHeaders { get; } = SectionHeaderHelper.GetSectionHeaderInfoList(analyzer.Parser);
    public string SectionToSegment { get; } = ProgramHeaderHelper.GetSectionToSegmentMappingInfo(analyzer.Parser);
    public List<ELFSymbolTableInfo> SymbolTable { get; } = ReadSymbols(analyzer.Parser, SectionType.SHT_SYMTAB);
    public List<ELFSymbolTableInfo> DynsymTable { get; } = ReadSymbols(analyzer.Parser, SectionType.SHT_DYNSYM);
    public List<ELFDynamicSectionInfo> DynamicSection { get; } = DynamicHelper.GetDynamicSectionInfoList(analyzer.Parser);
    public string VersionSymbolInfo { get; } = analyzer.GetFormattedVersionSymbolInfo();
    public string VersionDependencyInfo { get; } = analyzer.GetFormattedVersionDependencyInfo();
    public string VersionDefinitionInfo { get; } = VersionSymbolFormatter.GetFormattedVersionDefinitionInfo(analyzer.Parser);
    private RelocationLists Relocations { get; } = new(analyzer.Parser);
    public List<ELFRelocationInfo> RelaDyn => Relocations.Other;
    public List<ELFRelocationInfo> RelaPlt => Relocations.Plt;
    public List<ELFGotInfo> GotPlt { get; } = GotHelper.GetGotInfoList(analyzer.Parser, ".got.plt");
    public List<ELFGotInfo> Got { get; } = GotHelper.GetGotInfoList(analyzer.Parser, ".got");
    public string NoteInfo { get; } = analyzer.GetFormattedNotesInfo();
    public string AttributeInfo { get; } = AttributesHelper.GetAttributeInfo(analyzer.Parser);
    public string ExidxInfo { get; } = ExidxInfoHelper.GetExidxInfo(analyzer.Parser);

    private static List<ELFSymbolTableInfo> ReadSymbols(ELFParser parser, SectionType type) => SymbolTableHelper.GetSymbolTableInfoList(parser, type);

    private sealed class RelocationLists
    {
        public List<ELFRelocationInfo> Other { get; } = [];
        public List<ELFRelocationInfo> Plt { get; } = [];

        internal RelocationLists(ELFParser parser)
        {
            foreach (var section in ELFRelocationReader.ReadAll(parser)) Append(parser, section);
        }

        private void Append(ELFParser parser, ELFRelocationSectionData section) =>
            Destination(section.Name).AddRange(ELFRelocationPresentation.FormatEntries(parser, section));

        private List<ELFRelocationInfo> Destination(string name) => name is ".rela.plt" or ".rel.plt" ? Plt : Other;
    }
}
