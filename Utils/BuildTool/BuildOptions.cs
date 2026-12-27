namespace BuildTool;

public sealed class BuildOptions
{
    public string OutDir { get; set; } = string.Empty;
    public string? Architecture { get; set; }
    public string? GodotPath { get; set; }
    public string? UpxPath { get; set; }
    public string? SevenZipPath { get; set; }
    public string? Format { get; set; }
    public string? SdkPath { get; set; }
    public string? NdkPath { get; set; }
    public string? JdkPath { get; set; }
    public string? KeystorePath { get; set; }
    public string? BundleId { get; set; }
    public string? TeamId { get; set; }
    public bool SkipAudio { get; set; }
    public bool? SkipUpx { get; set; }
    public bool DebugMode { get; set; }
    public bool DryRun { get; set; }
    public bool? Archive7Z { get; set; }
    public bool? ArchiveTarGz { get; set; }
    public bool SkipAllArchives { get; set; }
    public bool InstallOnDevice { get; set; }
    public bool Simulator { get; set; }
    public bool BuildIpa { get; set; }
    public bool AllArchitectures { get; set; }
    public string? TargetsFilter { get; set; }
    public bool ContinueOnError { get; set; }
    public int? MaxPostJobs { get; set; }
    public bool ShowHelp { get; set; }

    public BuildOptions CloneForJob(string? architecture, string outDir, bool skipAudio) => new()
    {
        OutDir = outDir,
        Architecture = architecture,
        GodotPath = GodotPath,
        UpxPath = UpxPath,
        SevenZipPath = SevenZipPath,
        Format = Format,
        SdkPath = SdkPath,
        NdkPath = NdkPath,
        JdkPath = JdkPath,
        KeystorePath = KeystorePath,
        BundleId = BundleId,
        TeamId = TeamId,
        SkipAudio = skipAudio,
        SkipUpx = SkipUpx,
        DebugMode = DebugMode,
        DryRun = DryRun,
        Archive7Z = Archive7Z,
        ArchiveTarGz = ArchiveTarGz,
        SkipAllArchives = SkipAllArchives,
        InstallOnDevice = InstallOnDevice,
        Simulator = Simulator,
        BuildIpa = BuildIpa,
        AllArchitectures = AllArchitectures,
        TargetsFilter = TargetsFilter,
        ContinueOnError = ContinueOnError,
        MaxPostJobs = MaxPostJobs,
        ShowHelp = ShowHelp
    };
}
