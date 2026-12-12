using System;
using System.Runtime.CompilerServices;
using bms_editer.Services;

namespace bms_editer.Tests;

// 테스트는 소리 없이 돈다. 장치로 나가는 표본만 무음이고, 재생 위치·버퍼 흐름은 실제 장치 그대로다.
// 소리를 직접 들어 봐야 할 때만 BMSEDITER_TEST_SOUND=1 을 준다.
internal static class SilentTestRun
{
    [ModuleInitializer]
    internal static void MuteAudioOutput() =>
        AudioOutput.Muted = Environment.GetEnvironmentVariable("BMSEDITER_TEST_SOUND") != "1";
}
