using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace bms_editer.Tests;

// 저장소 안의 약속이 서로 어긋나지 않았는지 본다. 이 저장소에는 CI 가 없어서(2026-12-05 에 넣지 않기로 했다)
// 릴리즈 전에 돌리는 `dotnet test` 가 마지막 관문이다.
public sealed class RepositoryConsistencyTests
{
    private const string AppProject = "muse dash bms editer/muse dash bms editer.csproj";
    private const string TestProject = "muse dash bms editer.Tests/muse dash bms editer.Tests.csproj";

    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "muse dash bms editer.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("저장소 루트를 찾지 못했습니다.");
    }

    private static string Read(string relativePath) => File.ReadAllText(Path.Combine(Root, relativePath));

    private static XDocument LoadXml(string relativePath) => XDocument.Load(Path.Combine(Root, relativePath));

    [Fact]
    public void 문서에_적힌_버전은_csproj_와_같다()
    {
        var version = LoadXml(AppProject).Descendants("Version").Single().Value.Trim();

        Assert.Contains($"version-{version}-", Read("README.md"));
        Assert.Contains($"**현재 버전**: v{version} ", Read("AGENTS.md"));
        Assert.Contains($", v{version})", Read("docs/issues/known_issues.md"));
    }

    // 다른 메이저나 프리뷰 SDK 가 깔려도 빌드가 그쪽으로 넘어가지 않게 고정한다.
    [Fact]
    public void SDK_고정은_프로젝트의_대상_프레임워크와_같은_메이저다()
    {
        using var json = JsonDocument.Parse(Read("global.json"));
        var sdk = json.RootElement.GetProperty("sdk");
        var major = Version.Parse(sdk.GetProperty("version").GetString()!).Major;

        Assert.False(sdk.GetProperty("allowPrerelease").GetBoolean());
        foreach (var project in new[] { AppProject, TestProject })
            Assert.Equal($"net{major}.0", LoadXml(project).Descendants("TargetFramework").Single().Value);
    }

    // Avalonia 패키지 중 일부만 올라가면 빌드는 되지만 실행 때 MissingMethodException 으로 창이 안 뜬다.
    // (AvaloniaUI.DiagnosticsSupport 는 버전 체계가 따로라 뺀다)
    [Fact]
    public void 앱과_테스트의_Avalonia_패키지는_모두_같은_버전이다()
    {
        var packages = new[] { AppProject, TestProject }
            .SelectMany(project => LoadXml(project).Descendants("PackageReference"))
            .Select(p => (Name: (string?)p.Attribute("Include") ?? "", Version: (string?)p.Attribute("Version") ?? ""))
            .Where(p => p.Name == "Avalonia" || p.Name.StartsWith("Avalonia.", StringComparison.Ordinal))
            .ToList();

        Assert.True(packages.Count >= 6, $"Avalonia 패키지를 {packages.Count}개만 찾았습니다.");
        Assert.True(packages.Select(p => p.Version).Distinct().Count() == 1,
            "Avalonia 버전이 갈렸습니다: " + string.Join(", ", packages.Select(p => $"{p.Name}={p.Version}")));
    }

    // AGENTS.md 맨 위의 패키징 규칙. 공개하는 2번에 게임 그림이 들어가거나 exe 이름이 바뀌면 안 된다.
    [Theory]
    [InlineData("release", "false", "muse dash 1 bms editer 2", @"..\publish\release\")]
    [InlineData("personal", "true", "muse dash 1 bms editer 1", @"..\publish\personal\")]
    public void 배포_프로필은_패키징_규칙을_지킨다(string profile, string embedsIcons, string assemblyName, string publishDir)
    {
        var properties = LoadXml($"muse dash bms editer/Properties/PublishProfiles/{profile}.pubxml").Descendants("PropertyGroup").Single();

        Assert.Equal(embedsIcons, properties.Element("EmbedNoteIcons")?.Value);
        Assert.Equal(assemblyName, properties.Element("AssemblyName")?.Value);
        Assert.Equal(publishDir, properties.Element("PublishDir")?.Value);
        Assert.Equal("true", properties.Element("PublishSingleFile")?.Value);
        Assert.Equal("true", properties.Element("SelfContained")?.Value);
    }

    [Fact]
    public void 게임_그림과_배포_산출물은_저장소에서_빠져_있다()
    {
        var ignored = Read(".gitignore").Split('\n').Select(line => line.Trim()).ToArray();

        Assert.Contains("note_icons/", ignored);
        Assert.Contains("publish/", ignored);
    }

    // 파일을 옮기거나 이름을 바꾸면 문서 링크가 조용히 깨지고, 다음 작업자는 "그런 문서가 없다"며 같은 조사를 되풀이한다.
    [Fact]
    public void 문서의_상대_링크는_모두_실제_파일을_가리킨다()
    {
        var broken = new List<string>();
        var checkedLinks = 0;

        foreach (var file in MarkdownFiles(Root))
        {
            // 코드 블록 안의 ](...) 는 링크가 아니다.
            var text = Regex.Replace(File.ReadAllText(file), "```.*?```", "", RegexOptions.Singleline);

            foreach (Match match in Regex.Matches(text, @"\]\(([^)\s]+)\)"))
            {
                var link = match.Groups[1].Value;
                var path = Uri.UnescapeDataString(link.Split('#')[0]);
                if (path.Length == 0 || Regex.IsMatch(link, "^[a-zA-Z][a-zA-Z0-9+.-]*:"))
                    continue;

                checkedLinks++;
                var target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, path));
                if (!File.Exists(target) && !Directory.Exists(target))
                    broken.Add($"{Path.GetRelativePath(Root, file)} → {link}");
            }
        }

        Assert.True(checkedLinks > 100, $"링크를 {checkedLinks}개만 찾았습니다. 문서 위치가 바뀌었는지 확인하십시오.");
        Assert.True(broken.Count == 0, "깨진 문서 링크:\n" + string.Join("\n", broken));
    }

    private static IEnumerable<string> MarkdownFiles(string directory)
    {
        string[] skipped = [".git", "bin", "obj", "publish", "TestResults", ".vs", "node_modules", ".venv"];

        return Directory.EnumerateFiles(directory, "*.md").Concat(
            Directory.EnumerateDirectories(directory)
                .Where(child => !skipped.Contains(Path.GetFileName(child), StringComparer.OrdinalIgnoreCase))
                .SelectMany(MarkdownFiles));
    }
}
