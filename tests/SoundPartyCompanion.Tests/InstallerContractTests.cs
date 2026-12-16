using System.Xml.Linq;
using SoundPartyCompanion.Core.Audio;
using Xunit;

namespace SoundPartyCompanion.Tests;

// Source contract checks complement ISCC compilation, not real installation tests.
public sealed class InstallerContractTests
{
    private static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "SoundPartyCompanion.sln")))
                    return directory.FullName;
                directory = directory.Parent;
            }
            throw new DirectoryNotFoundException("Project root not found.");
        }
    }

    private static string Installer => File.ReadAllText(Path.Combine(Root, "installer", "SoundPartyCompanion.iss"));

    [Fact]
    public void BundledEqualizerAcceptsEnglishAndChineseOnlyAfterCheckingStereo()
    {
        var setup = File.ReadAllText(Path.Combine(Root, "installer", "equalizer-apo", "Setup.iss"));
        var validate = setup.Split("function ValidateStereoSpeaker(", StringSplitOptions.None)[1]
            .Split("function InitializeSetup", StringSplitOptions.None)[0];

        Assert.Contains("(State and 15) <> 1", validate);
        Assert.Contains("(Ord(Format[11]) <> 2) or (Ord(Format[12]) <> 0)", validate);
        Assert.Contains("Name = 'xiaomisoundparty'", validate);
        Assert.Contains("Name = 'xiaomi蓝牙音箱pro'", validate);
        Assert.Contains("Name = '小米蓝牙音箱pro'", validate);
        Assert.True(validate.IndexOf("Ord(Format[11])", StringComparison.Ordinal) <
                    validate.IndexOf("Name = 'xiaomisoundparty'", StringComparison.Ordinal));
    }

    [Fact]
    public void BundledEqualizerExitCodesMatchApplication()
    {
        var setup = File.ReadAllText(Path.Combine(Root, "installer", "equalizer-apo", "Setup.iss"));
        foreach (var failure in Enum.GetValues<SpeakerEqualizerSetupFailure>().Where(failure => (int)failure >= 20))
            Assert.Contains($"Exit{failure} = {(int)failure};", setup);
    }

    [Fact]
    public void AppAndInstallerHaveConsistentReleaseVersion()
    {
        var project = XDocument.Load(Path.Combine(Root, "src", "SoundPartyCompanion.App", "SoundPartyCompanion.App.csproj"));
        var version = Assert.Single(project.Descendants("Version")).Value;
        Assert.Contains($"#define MyAppVersion \"{version}\"", Installer);
        Assert.Equal(version + ".0", Assert.Single(project.Descendants("FileVersion")).Value);
        Assert.Equal(version, typeof(App.App).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion);
    }

    [Fact]
    public void PayloadContainsOnlyTheApplicationEqualizerSetupAndRequiredNotices()
    {
        var files = Installer.Split("[Files]", StringSplitOptions.None)[1].Split("[Icons]", StringSplitOptions.None)[0];
        string[] expected =
        [
            "{#MyAppExeName}",
            "LICENSE",
            "THIRD-PARTY-NOTICES.md",
            @"licenses\dotnet-LICENSE.txt",
            @"licenses\dotnet-THIRD-PARTY-NOTICES.txt",
            @"licenses\windowsdesktop-LICENSE.txt",
            @"licenses\windowsdesktop-THIRD-PARTY-NOTICES.txt",
            @"licenses\inno-LICENSE.txt",
            @"licenses\windows-sdk-license.rtf",
            @"licenses\cswinrt-LICENSE.txt",
            @"licenses\EqualizerAPO-LICENSE.txt",
            @"licenses\FFTW-COPYING.txt",
            @"licenses\libsndfile-COPYING.txt",
            @"equalizer-apo\SoundPartyCompanion.EqualizerSetup.exe"
        ];
        var sources = files.Split('\n')
            .Where(line => line.StartsWith("Source:", StringComparison.Ordinal))
            .Select(line => line.Split('"')[1]);
        Assert.Equal(expected.Select(path => @"..\artifacts\publish\win-x64\" + path).Order(), sources.Order());
        Assert.DoesNotContain("recursesubdirs", files);
        Assert.DoesNotContain("\\*", files);
    }

    [Fact]
    public void InstallerUsesCurrentUserWindows11AndAppIdentity()
    {
        Assert.Contains("PrivilegesRequired=lowest", Installer);
        Assert.Contains("MinVersion=10.0.22000", Installer);
        Assert.Contains("ArchitecturesAllowed=x64os", Installer);
        Assert.Contains("SetupIconFile=..\\src\\SoundPartyCompanion.App\\Assets\\app.ico", Installer);
        Assert.Contains("AppMutex=Local\\SoundPartyCompanion.App.v1.Mutex", Installer);
        Assert.Contains("RestartApplications=no", Installer);
    }

    [Fact]
    public void StartupMatchesApplicationAndPreservesExistingPreference()
    {
        Assert.Contains(" --startup\"; Check: ShouldRegisterStartup", Installer);
        Assert.DoesNotContain("[Tasks]", Installer);
        Assert.DoesNotContain("uninsdeletevalue", Installer);
        Assert.Contains("Result := RegValueExists(HKCU, RunKey, RunValue)", Installer);
        Assert.Contains("CompareText(Trim(Command)", Installer);
        Assert.Contains("RegDeleteValue(HKCU, RunKey, RunValue)", Installer);
    }

    [Fact]
    public void UninstallDefaultsToPreservingDataAndNeverRecursivelyDeletes()
    {
        Assert.Contains("if UninstallSilent then Exit", Installer);
        Assert.Contains("MB_YESNO or MB_DEFBUTTON2, IDNO", Installer);
        Assert.Contains("FileAttributeReparsePoint", Installer);
        Assert.Contains("FindFirst(Path, FileInfo)", Installer);
        Assert.Contains("FindClose(FileInfo)", Installer);
        Assert.DoesNotContain("GetFileAttributesW@", Installer);
        Assert.Contains("settings.json.tmp", Installer);
        Assert.Contains("speaker-selection.json.tmp", Installer);
        Assert.Contains("for Index := 1 to 3", Installer);
        Assert.DoesNotContain("DelTree", Installer);
        Assert.DoesNotContain("[UninstallDelete]", Installer);
    }

    [Fact]
    public void PackagingRequiresTestsVersionAndOfficialCompilerSignature()
    {
        var packaging = File.ReadAllText(Path.Combine(Root, "scripts", "package.ps1"));
        var bootstrap = File.ReadAllText(Path.Combine(Root, "scripts", "install-inno.ps1"));
        Assert.Contains("-Task All", packaging);
        Assert.Contains("$counters.passed -ne [int]$counters.total", packaging);
        Assert.Contains("$appMetadata.ProductVersion -ne $version", packaging);
        Assert.Contains(".sha256", packaging);
        Assert.Contains("$signature.Status -ne 'Valid'", bootstrap);
        Assert.Contains("CN=Pyrsys", bootstrap);
        Assert.Contains("/PORTABLE=1", bootstrap);
        Assert.Contains("-WindowStyle Hidden", bootstrap);
    }
}
