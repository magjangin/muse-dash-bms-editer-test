using System;
using System.IO;
using System.Threading.Tasks;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

public sealed class OggExternalReloadTests : IDisposable
{
    // 0.3초 / 0.6초 8kHz mono libvorbis 유효 OGG 픽스처
    private const string ShortOggBase64 =
        "T2dnUwACAAAAAAAAAABTGJmsAAAAAHsETaABHgF2b3JiaXMAAAAAAUAfAAAAAAAAsDYAAAAAAACZAU9nZ1MAAAAAAAAAAAAAUxiZrAEAAAAb8OGtCz////////////+1A3ZvcmJpcwwAAABMYXZmNjIuNS4xMDEBAAAAHwAAAGVuY29kZXI9TGF2YzYyLjE1LjEwMCBsaWJ2b3JiaXMBBXZvcmJpcxJCQ1YBAAABAAxSFCElGVNKYwiVUlIpBR1jUFtHHWPUOUYhZBBTiEkZpXtPKpVYSsgRUlgpRR1TTFNJlVKWKUUdYxRTSCFT1jFloXMUS4ZJCSVsTa50FkvomWOWMUYdY85aSp1j1jFFHWNSUkmhcxg6ZiVkFDpGxehifDA6laJCKL7H3lLpLYWKW4q91xpT6y2EGEtpwQhhc+211dxKasUYY4wxxsXiUyiC0JBVAAABAABABAFCQ1YBAAoAAMJQDEVRgNCQVQBABgCAABRFcRTHcRxHkiTLAkJDVgEAQAAAAgAAKI7hKJIjSZJkWZZlWZameZaouaov+64u667t6roOhIasBADIAAAYhiGH3knMkFOQSSYpVcw5CKH1DjnlFGTSUsaYYoxRzpBTDDEFMYbQKYUQ1E45pQwiCENInWTOIEs96OBi5zgQGrIiAIgCAACMQYwhxpBzDEoGIXKOScggRM45KZ2UTEoorbSWSQktldYi55yUTkompbQWUsuklNZCKwUAAAQ4AAAEWAiFhqwIAKIAABCDkFJIKcSUYk4xh5RSjinHkFLMOcWYcowx6CBUzDHIHIRIKcUYc0455iBkDCrmHIQMMgEAAAEOAAABFkKhISsCgDgBAIMkaZqlaaJoaZooeqaoqqIoqqrleabpmaaqeqKpqqaquq6pqq5seZ5peqaoqp4pqqqpqq5rqqrriqpqy6ar2rbpqrbsyrJuu7Ks256qyrapurJuqq5tu7Js664s27rkearqmabreqbpuqrr2rLqurLtmabriqor26bryrLryratyrKua6bpuqKr2q6purLtyq5tu7Ks+6br6rbqyrquyrLu27au+7KtC7vourauyq6uq7Ks67It67Zs20LJ81TVM03X9UzTdVXXtW3VdW1bM03XNV1XlkXVdWXVlXVddWVb90zTdU1XlWXTVWVZlWXddmVXl0XXtW1Vln1ddWVfl23d92VZ133TdXVblWXbV2VZ92Vd94VZt33dU1VbN11X103X1X1b131htm3fF11X11XZ1oVVlnXf1n1lmHWdMLqurqu27OuqLOu+ruvGMOu6MKy6bfyurQvDq+vGseu+rty+j2rbvvDqtjG8um4cu7Abv+37xrGpqm2brqvrpivrumzrvm/runGMrqvrqiz7uurKvm/ruvDrvi8Mo+vquirLurDasq/Lui4Mu64bw2rbwu7aunDMsi4Mt+8rx68LQ9W2heHVdaOr28ZvC8PSN3a+AACAAQcAgAATykChISsCgDgBAAYhCBVjECrGIIQQUgohpFQxBiFjDkrGHJQQSkkhlNIqxiBkjknIHJMQSmiplNBKKKWlUEpLoZTWUmotptRaDKG0FEpprZTSWmopttRSbBVjEDLnpGSOSSiltFZKaSlzTErGoKQOQiqlpNJKSa1lzknJoKPSOUippNJSSam1UEproZTWSkqxpdJKba3FGkppLaTSWkmptdRSba21WiPGIGSMQcmck1JKSamU0lrmnJQOOiqZg5JKKamVklKsmJPSQSglg4xKSaW1kkoroZTWSkqxhVJaa63VmFJLNZSSWkmpxVBKa621GlMrNYVQUgultBZKaa21VmtqLbZQQmuhpBZLKjG1FmNtrcUYSmmtpBJbKanFFluNrbVYU0s1lpJibK3V2EotOdZaa0ot1tJSjK21mFtMucVYaw0ltBZKaa2U0lpKrcXWWq2hlNZKKrGVklpsrdXYWow1lNJiKSm1kEpsrbVYW2w1ppZibLHVWFKLMcZYc0u11ZRai621WEsrNcYYa2415VIAAMCAAwBAgAlloNCQlQBAFAAAYAxjjEFoFHLMOSmNUs45JyVzDkIIKWXOQQghpc45CKW01DkHoZSUQikppRRbKCWl1losAACgwAEAIMAGTYnFAQoNWQkARAEAIMYoxRiExiClGIPQGKMUYxAqpRhzDkKlFGPOQcgYc85BKRljzkEnJYQQQimlhBBCKKWUAgAAChwAAAJs0JRYHKDQkBUBQBQAAGAMYgwxhiB0UjopEYRMSielkRJaCylllkqKJcbMWomtxNhICa2F1jJrJcbSYkatxFhiKgAA7MABAOzAQig0ZCUAkAcAQBijFGPOOWcQYsw5CCE0CDHmHIQQKsaccw5CCBVjzjkHIYTOOecghBBC55xzEEIIoYMQQgillNJBCCGEUkrpIIQQQimldBBCCKGUUgoAACpwAAAIsFFkc4KRoEJDVgIAeQAAgDFKOSclpUYpxiCkFFujFGMQUmqtYgxCSq3FWDEGIaXWYuwgpNRajLV2EFJqLcZaQ0qtxVhrziGl1mKsNdfUWoy15tx7ai3GWnPOuQAA3AUHALADG0U2JxgJKjRkJQCQBwBAIKQUY4w5h5RijDHnnENKMcaYc84pxhhzzjnnFGOMOeecc4wx55xzzjnGmHPOOeecc84556CDkDnnnHPQQeicc845CCF0zjnnHIQQCgAAKnAAAAiwUWRzgpGgQkNWAgDhAACAMZRSSimllFJKqKOUUkoppZRSAiGllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimVUkoppZRSSimllFJKKaUAIN8KBwD/BxtnWEk6KxwNLjRkJQAQDgAAGMMYhIw5JyWlhjEIpXROSkklNYxBKKVzElJKKYPQWmqlpNJSShmElGILIZWUWgqltFZrKam1lFIoKcUaS0qppdYy5ySkklpLrbaYOQelpNZaaq3FEEJKsbXWUmuxdVJSSa211lptLaSUWmstxtZibCWlllprqcXWWkyptRZbSy3G1mJLrcXYYosxxhoLAOBucACASLBxhpWks8LR4EJDVgIAIQEABDJKOeecgxBCCCFSijHnoIMQQgghREox5pyDEEIIIYSMMecghBBCCKGUkDHmHIQQQgghhFI65yCEUEoJpZRSSucchBBCCKWUUkoJIYQQQiillFJKKSGEEEoppZRSSiklhBBCKKWUUkoppYQQQiillFJKKaWUEEIopZRSSimllBJCCKGUUkoppZRSQgillFJKKaWUUkooIYRSSimllFJKCSWUUkoppZRSSikhlFJKKaWUUkoppQAAgAMHAIAAI+gko8oibDThwgMQAAAAAgACTACBAYKCUQgChBEIAAAAAAAIAPgAAEgKgIiIaOYMDhASFBYYGhweICIkAAAAAAAAAAAAAAAABE9nZ1MABGAJAAAAAAAAUxiZrAIAAACSxV7vCx0QEBEREBEREBsvmpmZkesN7CsAqACiooZpmMbGc8E0Te+6rut+ngKmmZmzk1cAsAUAAAAAiHAJopmZdeUVACgAAAAAgLBSAKaZmbOTVwDQBQAAAADI5p0CppmZs5NXAHAFAAAAAOiHmQCmmZmzk1cAcAEAAAAA/XwGppmZs5NXAHAlAAAAAOiHmQSmmZmzk1cA0CUAAAAAKOQdEqKZmXXlFQAoAQAAAIDMhQSilZnfyisA2BIAKgAQS2uadrdMAjp+6Kx/YwSG1Bd5mKFFyKgAc7i6eb/lgvJGOZmDGSUzJ5JR9G4fiXdlJN6Vkfig8fbI48veAw==";

    private const string LongOggBase64 =
        "T2dnUwACAAAAAAAAAAABdlafAAAAAFOsQicBHgF2b3JiaXMAAAAAAUAfAAAAAAAAsDYAAAAAAACZAU9nZ1MAAAAAAAAAAAAAAXZWnwEAAABpMTyGCz////////////+1A3ZvcmJpcwwAAABMYXZmNjIuNS4xMDEBAAAAHwAAAGVuY29kZXI9TGF2YzYyLjE1LjEwMCBsaWJ2b3JiaXMBBXZvcmJpcxJCQ1YBAAABAAxSFCElGVNKYwiVUlIpBR1jUFtHHWPUOUYhZBBTiEkZpXtPKpVYSsgRUlgpRR1TTFNJlVKWKUUdYxRTSCFT1jFloXMUS4ZJCSVsTa50FkvomWOWMUYdY85aSp1j1jFFHWNSUkmhcxg6ZiVkFDpGxehifDA6laJCKL7H3lLpLYWKW4q91xpT6y2EGEtpwQhhc+211dxKasUYY4wxxsXiUyiC0JBVAAABAABABAFCQ1YBAAoAAMJQDEVRgNCQVQBABgCAABRFcRTHcRxHkiTLAkJDVgEAQAAAAgAAKI7hKJIjSZJkWZZlWZameZaouaov+64u667t6roOhIasBADIAAAYhiGH3knMkFOQSSYpVcw5CKH1DjnlFGTSUsaYYoxRzpBTDDEFMYbQKYUQ1E45pQwiCENInWTOIEs96OBi5zgQGrIiAIgCAACMQYwhxpBzDEoGIXKOScggRM45KZ2UTEoorbSWSQktldYi55yUTkompbQWUsuklNZCKwUAAAQ4AAAEWAiFhqwIAKIAABCDkFJIKcSUYk4xh5RSjinHkFLMOcWYcowx6CBUzDHIHIRIKcUYc0455iBkDCrmHIQMMgEAAAEOAAABFkKhISsCgDgBAIMkaZqlaaJoaZooeqaoqqIoqqrleabpmaaqeqKpqqaquq6pqq5seZ5peqaoqp4pqqqpqq5rqqrriqpqy6ar2rbpqrbsyrJuu7Ks256qyrapurJuqq5tu7Js664s27rkearqmabreqbpuqrr2rLqurLtmabriqor26bryrLryratyrKua6bpuqKr2q6purLtyq5tu7Ks+6br6rbqyrquyrLu27au+7KtC7vourauyq6uq7Ks67It67Zs20LJ81TVM03X9UzTdVXXtW3VdW1bM03XNV1XlkXVdWXVlXVddWVb90zTdU1XlWXTVWVZlWXddmVXl0XXtW1Vln1ddWVfl23d92VZ133TdXVblWXbV2VZ92Vd94VZt33dU1VbN11X103X1X1b131htm3fF11X11XZ1oVVlnXf1n1lmHWdMLqurqu27OuqLOu+ruvGMOu6MKy6bfyurQvDq+vGseu+rty+j2rbvvDqtjG8um4cu7Abv+37xrGpqm2brqvrpivrumzrvm/runGMrqvrqiz7uurKvm/ruvDrvi8Mo+vquirLurDasq/Lui4Mu64bw2rbwu7aunDMsi4Mt+8rx68LQ9W2heHVdaOr28ZvC8PSN3a+AACAAQcAgAATykChISsCgDgBAAYhCBVjECrGIIQQUgohpFQxBiFjDkrGHJQQSkkhlNIqxiBkjknIHJMQSmiplNBKKKWlUEpLoZTWUmotptRaDKG0FEpprZTSWmopttRSbBVjEDLnpGSOSSiltFZKaSlzTErGoKQOQiqlpNJKSa1lzknJoKPSOUippNJSSam1UEproZTWSkqxpdJKba3FGkppLaTSWkmptdRSba21WiPGIGSMQcmck1JKSamU0lrmnJQOOiqZg5JKKamVklKsmJPSQSglg4xKSaW1kkoroZTWSkqxhVJaa63VmFJLNZSSWkmpxVBKa621GlMrNYVQUgultBZKaa21VmtqLbZQQmuhpBZLKjG1FmNtrcUYSmmtpBJbKanFFluNrbVYU0s1lpJibK3V2EotOdZaa0ot1tJSjK21mFtMucVYaw0ltBZKaa2U0lpKrcXWWq2hlNZKKrGVklpsrdXYWow1lNJiKSm1kEpsrbVYW2w1ppZibLHVWFKLMcZYc0u11ZRai621WEsrNcYYa2415VIAAMCAAwBAgAlloNCQlQBAFAAAYAxjjEFoFHLMOSmNUs45JyVzDkIIKWXOQQghpc45CKW01DkHoZSUQikppRRbKCWl1losAACgwAEAIMAGTYnFAQoNWQkARAEAIMYoxRiExiClGIPQGKMUYxAqpRhzDkKlFGPOQcgYc85BKRljzkEnJYQQQimlhBBCKKWUAgAAChwAAAJs0JRYHKDQkBUBQBQAAGAMYgwxhiB0UjopEYRMSielkRJaCylllkqKJcbMWomtxNhICa2F1jJrJcbSYkatxFhiKgAA7MABAOzAQig0ZCUAkAcAQBijFGPOOWcQYsw5CCE0CDHmHIQQKsaccw5CCBVjzjkHIYTOOecghBBC55xzEEIIoYMQQgillNJBCCGEUkrpIIQQQimldBBCCKGUUgoAACpwAAAIsFFkc4KRoEJDVgIAeQAAgDFKOSclpUYpxiCkFFujFGMQUmqtYgxCSq3FWDEGIaXWYuwgpNRajLV2EFJqLcZaQ0qtxVhrziGl1mKsNdfUWoy15tx7ai3GWnPOuQAA3AUHALADG0U2JxgJKjRkJQCQBwBAIKQUY4w5h5RijDHnnENKMcaYc84pxhhzzjnnFGOMOeecc4wx55xzzjnGmHPOOeecc84556CDkDnnnHPQQeicc845CCF0zjnnHIQQCgAAKnAAAAiwUWRzgpGgQkNWAgDhAACAMZRSSimllFJKqKOUUkoppZRSAiGllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimVUkoppZRSSimllFJKKaUAIN8KBwD/BxtnWEk6KxwNLjRkJQAQDgAAGMMYhIw5JyWlhjEIpXROSkklNYxBKKVzElJKKYPQWmqlpNJSShmElGILIZWUWgqltFZrKam1lFIoKcUaS0qppdYy5ySkklpLrbaYOQelpNZaaq3FEEJKsbXWUmuxdVJSSa211lptLaSUWmstxtZibCWlllprqcXWWkyptRZbSy3G1mJLrcXYYosxxhoLAOBucACASLBxhpWks8LR4EJDVgIAIQEABDJKOeecgxBCCCFSijHnoIMQQgghREox5pyDEEIIIYSMMecghBBCCKGUkDHmHIQQQgghhFI65yCEUEoJpZRSSucchBBCCKWUUkoJIYQQQiillFJKKSGEEEoppZRSSiklhBBCKKWUUkoppYQQQiillFJKKaWUEEIopZRSSimllBJCCKGUUkoppZRSQgillFJKKaWUUkooIYRSSimllFJKCSWUUkoppZRSSikhlFJKKaWUUkoppQAAgAMHAIAAI+gko8oibDThwgMQAAAAAgACTACBAYKCUQgChBEIAAAAAAAIAPgAAEgKgIiIaOYMDhASFBYYGhweICIkAAAAAAAAAAAAAAAABE9nZ1MABMASAAAAAAAAAXZWnwIAAADjyemXFB0QEBEREBEREBEREBAREBERERAgmpmZkesN7CsAqACiooZpmMbGc8E0Te+6rut+ngKmmZmzk1cAsAUAAAAAiHAJopmZdeUVACgAAAAAgLBSAKaZmbOTVwDQBQAAAADI5p0CppmZs5NXAHAFAAAAAOiHmQCmmZmzk1cAcAEAAAAA/XwGppmZs5NXAHAlAAAAAOiHmQSmmZmzk1cA0CUAAAAAKOQdEqKZmXXlFQAoAQAAAIDMhQSmmZmzk1cAsCUAAAAAiK0pAaaZmXMnrwDgSQAAAAAwy8clppmZs5NXAPAAAAAAALN6HKaZmbOTVwDwBAAAAACYMQ6mmZmzk1cAsAUAAAAAqN+rBaKZmXXlFQAoAAAAAED07giimZl15RUAdAEAAAAAzFNCAKaZmbOTVwBwBQAAAADI33sEppmZs5NXAHAFAAAAAOjbTQCimZnTlVcAcAEAAABA6LMJlpSZt8IrALglAOQAQCQc2Ri0psHs83sdJAcpwze9eyc=";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bms-ogg-reload-" + Guid.NewGuid().ToString("N"));

    public OggExternalReloadTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string WriteOgg(string name, string base64)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, Convert.FromBase64String(base64));
        return path;
    }

    [Fact]
    public async Task 밖에서_OGG를_고치면_알아채고_한_번만_알린다()
    {
        var path = WriteOgg("music.ogg", ShortOggBase64);
        using var vm = new MainWindowViewModel();

        Assert.True(OggLoadResult.Loaded == await vm.LoadOggAsync(path), vm.LastErrorMessage);
        Assert.True(vm.HasOggLoaded);
        Assert.Equal(path, vm.OggFilePath);
        Assert.False(vm.HasExternalOggChange());
        Assert.False(vm.ShouldNotifyExternalOggChange());

        // 외부 프로그램에서 OGG 파일을 덮어쓴 상황 시뮬레이션
        File.WriteAllBytes(path, Convert.FromBase64String(LongOggBase64));

        Assert.True(vm.HasExternalOggChange());
        Assert.True(vm.ShouldNotifyExternalOggChange());
        // 같은 변경에 대해서는 창을 오갈 때마다 다시 묻지 않는다
        Assert.False(vm.ShouldNotifyExternalOggChange());

        // 또 한 번 바뀌면 다시 알린다
        File.WriteAllBytes(path, Convert.FromBase64String(ShortOggBase64));
        Assert.True(vm.ShouldNotifyExternalOggChange());
    }

    [Fact]
    public async Task OGG를_재로드하면_새_음원으로_갱신되고_재생_커서가_보존된다()
    {
        var path = WriteOgg("music.ogg", LongOggBase64);
        using var vm = new MainWindowViewModel();

        Assert.True(OggLoadResult.Loaded == await vm.LoadOggAsync(path), vm.LastErrorMessage);
        var originalDuration = vm.OggDurationSeconds;
        Assert.True(originalDuration > 0.5);

        vm.ScrubPreview(0.25 / originalDuration);
        var cursorBefore = vm.PlaybackPositionSeconds;
        Assert.True(vm.IsPlaybackCursorVisible);

        // 외부 수정 후 재로드
        File.WriteAllBytes(path, Convert.FromBase64String(ShortOggBase64));
        Assert.True(vm.HasExternalOggChange());

        Assert.True(OggLoadResult.Loaded == await vm.ReloadOggAsync(preserveCursor: true), vm.LastErrorMessage);
        Assert.True(vm.OggDurationSeconds < originalDuration);
        Assert.False(vm.HasExternalOggChange());
        Assert.True(vm.IsPlaybackCursorVisible);
        Assert.InRange(vm.PlaybackPositionSeconds, cursorBefore - 0.02, cursorBefore + 0.02);
    }

    [Fact]
    public async Task OGG가_더_짧아지면_재로드_시_재생_커서가_새_길이에_맞게_클램프된다()
    {
        var path = WriteOgg("music.ogg", LongOggBase64);
        using var vm = new MainWindowViewModel();

        Assert.True(OggLoadResult.Loaded == await vm.LoadOggAsync(path), vm.LastErrorMessage);
        vm.ScrubPreview(0.95);
        Assert.True(vm.PlaybackPositionSeconds > 0.45);

        File.WriteAllBytes(path, Convert.FromBase64String(ShortOggBase64));
        Assert.True(OggLoadResult.Loaded == await vm.ReloadOggAsync(preserveCursor: true), vm.LastErrorMessage);

        Assert.True(vm.PlaybackPositionSeconds <= vm.OggDurationSeconds);
        Assert.True(vm.IsPlaybackCursorVisible);
    }

    [Fact]
    public async Task OGG_재로드가_실패해도_기존_음원과_파형은_그대로_남는다()
    {
        var path = WriteOgg("music.ogg", ShortOggBase64);
        using var vm = new MainWindowViewModel();

        Assert.True(OggLoadResult.Loaded == await vm.LoadOggAsync(path), vm.LastErrorMessage);
        var prevDuration = vm.OggDurationSeconds;
        var prevPeaks = vm.OggPeaks;

        File.WriteAllText(path, "not a valid ogg file");

        Assert.Equal(OggLoadResult.Failed, await vm.ReloadOggAsync(preserveCursor: true));
        Assert.NotNull(vm.LastErrorMessage);
        Assert.Equal(prevDuration, vm.OggDurationSeconds);
        Assert.Same(prevPeaks, vm.OggPeaks);
        Assert.Equal("music.ogg", vm.OggFileName);
    }

    [Fact]
    public async Task ClearAudio는_OGG_경로와_외부변경_추적을_초기화한다()
    {
        var path = WriteOgg("music.ogg", ShortOggBase64);
        using var vm = new MainWindowViewModel();

        Assert.True(OggLoadResult.Loaded == await vm.LoadOggAsync(path), vm.LastErrorMessage);
        vm.ClearAudio();

        Assert.False(vm.HasOggLoaded);
        Assert.Null(vm.OggFilePath);
        Assert.Null(vm.OggFileName);
        Assert.False(vm.HasExternalOggChange());
        Assert.Equal(OggLoadResult.Failed, await vm.ReloadOggAsync());
    }

    // 읽는 사이 음원을 비우거나 다른 문서를 열면 그 결과는 버려진다. 실패가 아니므로 화면이 실패 창을 띄우면 안 된다.
    // 예전에는 둘 다 false 라서, 곡을 연달아 열면 이유가 빈 "열지 못했습니다" 창이 떴다.
    [Fact]
    public async Task 읽는_사이_음원을_비우면_실패가_아니라_밀려난_것으로_알린다()
    {
        var path = WriteOgg("music.ogg", LongOggBase64);
        using var vm = new MainWindowViewModel();

        var loading = vm.LoadOggAsync(path);
        vm.ClearAudio();

        Assert.Equal(OggLoadResult.Superseded, await loading);
        Assert.Null(vm.LastErrorMessage);
        Assert.False(vm.HasOggLoaded);
    }

    [Fact]
    public async Task 읽지_못하는_파일도_그_사이_밀려났으면_실패로_알리지_않는다()
    {
        var broken = Path.Combine(_root, "broken.ogg");
        File.WriteAllText(broken, "not a valid ogg file");
        using var vm = new MainWindowViewModel();

        var loading = vm.LoadOggAsync(broken);
        vm.ClearAudio();

        Assert.Equal(OggLoadResult.Superseded, await loading);
        Assert.Null(vm.LastErrorMessage);
    }

    [Fact]
    public async Task 새_문서를_열_때마다_문서_번호가_늘어난다()
    {
        using var vm = new MainWindowViewModel();
        var before = vm.DocumentGeneration;

        await vm.NewFileCommand.ExecuteAsync(null);

        Assert.True(vm.DocumentGeneration > before);
    }
}
