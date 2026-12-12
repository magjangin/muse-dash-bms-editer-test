using System.Globalization;
using System.Text;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.16: 대소문자 무시 정규식이 사용자 PC 의 문화권(터키어 등)에 따라 달라지지 않는지.
// 터키어에서는 'i' 의 대문자가 'İ', 'I' 의 소문자가 'ı' 라서, 문화권을 따르는 대소문자 무시는
// 소문자로 적은 "#title", "#playlevel", "#wav01" 을 못 알아본다.
public sealed class AuditV0216Tests
{
    [Theory]
    [InlineData("tr-TR")]
    [InlineData("az-Latn-AZ")]
    public void 소문자_헤더는_터키어_문화권에서도_읽힌다(string cultureName)
    {
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;
        try
        {
            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            var lines = new[]
            {
                "#title Iris",
                "#artist Kiri",
                "#genre Indie",
                "#playlevel 9",
                "#bpm 150",
                "#wavi1 kick.wav",
                "#00113:i100",
            };

            var result = BmsParser.ParseLines(lines, Encoding.UTF8, directory: "");

            Assert.Equal("Iris", result.Chart.Header.Title);
            Assert.Equal("Kiri", result.Chart.Header.Artist);
            Assert.Equal("Indie", result.Chart.Header.Genre);
            Assert.Equal("9", result.Chart.Header.Level);
            Assert.Equal(150.0, result.Chart.Header.Bpm);
            Assert.Contains(result.WavItems, w => w.Key == "I1");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    // 런타임에 만드는 정규식(new Regex(..., IgnoreCase))은 만들 때의 문화권을 따른다.
    // 터키어 PC 에서 "0101_AIR.png" 가 (road|air) 에 안 걸려 노트 그림을 하나도 못 가져왔다.
    // 앞으로 새로 넣는 정규식도 빠뜨리지 않도록, 앱 어셈블리의 모든 정규식을 훑어 확인한다.
    [Fact]
    public void 대소문자_무시_정규식은_모두_CultureInvariant_를_켠다()
    {
        var assembly = typeof(BmsParser).Assembly;
        var checkedCount = 0;
        var offenders = new System.Collections.Generic.List<string>();

        foreach (var type in assembly.GetTypes())
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;

            foreach (var field in type.GetFields(flags))
            {
                if (field.FieldType != typeof(System.Text.RegularExpressions.Regex) || type.ContainsGenericParameters)
                    continue;
                Check($"{type.Name}.{field.Name}", field.GetValue(null) as System.Text.RegularExpressions.Regex);
            }

            foreach (var method in type.GetMethods(flags))
            {
                if (method.ReturnType != typeof(System.Text.RegularExpressions.Regex)
                    || method.GetParameters().Length != 0 || method.ContainsGenericParameters
                    || !method.IsDefined(typeof(System.Text.RegularExpressions.GeneratedRegexAttribute), false))
                {
                    continue;
                }
                Check($"{type.Name}.{method.Name}()", method.Invoke(null, null) as System.Text.RegularExpressions.Regex);
            }
        }

        Assert.True(checkedCount >= 15, $"정규식을 {checkedCount}개밖에 못 찾았습니다. 검사 방식이 깨졌는지 확인하세요.");
        Assert.Empty(offenders);

        void Check(string name, System.Text.RegularExpressions.Regex? regex)
        {
            if (regex is null)
                return;
            checkedCount++;
            var options = regex.Options;
            if (options.HasFlag(System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                && !options.HasFlag(System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            {
                offenders.Add(name);
            }
        }
    }
}
