using bms_editer.Views.Controls;
using Microsoft.Web.WebView2.Core;
using Xunit;

namespace bms_editer.Tests;

// v0.2.25: 영상 엔진 프로세스가 죽으면 영상이 꺼진 채 남던 문제.
// 되살아나는지는 실제 앱에서 프로세스를 하나씩 끊어 확인했다(WebView2 는 헤드리스로 못 돌린다).
public sealed class AuditV0225Tests
{
    // GPU 가 죽으면 화면만, 렌더러·브라우저가 죽으면 엔진부터 되살린다. 나머지는 건드리지 않는다.
    [Theory]
    [InlineData(CoreWebView2ProcessFailedKind.BrowserProcessExited, nameof(VideoPreviewControl.EngineRecovery.RestartEngine))]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessExited, nameof(VideoPreviewControl.EngineRecovery.RestartEngine))]
    [InlineData(CoreWebView2ProcessFailedKind.GpuProcessExited, nameof(VideoPreviewControl.EngineRecovery.ReloadVideo))]
    [InlineData(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive, nameof(VideoPreviewControl.EngineRecovery.None))]
    [InlineData(CoreWebView2ProcessFailedKind.UtilityProcessExited, nameof(VideoPreviewControl.EngineRecovery.None))]
    public void 영상_엔진_실패_종류마다_되살릴_범위를_가린다(CoreWebView2ProcessFailedKind kind, string expected) =>
        Assert.Equal(expected, VideoPreviewControl.GetRecovery(kind).ToString());
}
