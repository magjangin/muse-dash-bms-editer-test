using System;

namespace bms_editer.Services;

// 장치로 나가는 소리를 통째로 끄는 스위치. 테스트와 에이전트 자동 실행용이고, 앱 화면에는 없다.
//
// 장치는 그대로 열고 버퍼도 그대로 흘려보내되 내용만 무음으로 바꾼다. 장치를 아예 안 열면 재생 위치·완료 신호를
// 보는 테스트가 아무것도 확인하지 못한다. 사용자 음량(0%)과 달리 믹서 계산에는 손대지 않는다.
internal static class AudioOutput
{
    public const string MuteVariable = "BMSEDITER_MUTE";

    // 코딩 에이전트(Antigravity, Claude Code, Codex 등)나 CI가 앱을 직접 실행할 때는
    // 별도 환경 변수 없이도 자동 무음 처리하고, 사람이 직접 실행할 때는 소리가 정상 출력된다.
    private static readonly string[] AgentEnvironmentVariables =
    {
        "ANTIGRAVITY_AGENT",
        "ANTIGRAVITY_CONVERSATION_ID",
        "ANTIGRAVITY_TRAJECTORY_ID",
        "CLAUDECODE",
        "CLAUDE_CODE_ENTRYPOINT",
        "CODEX_CI",
        "CODEX_SANDBOX",
        "CODEX_THREAD_ID",
        "GEMINI_CLI",
        "CURSOR_AGENT",
        "AIDER",
        "OPENCODE",
        "CI",
        "GITHUB_ACTIONS",
        "TF_BUILD",
    };

    // 테스트 어셈블리는 SilentTestRun에서 켠다. 앱은 ① BMSEDITER_MUTE(1/0) 우선, ② 에이전트/CI 환경 자동 무음.
    public static volatile bool Muted = ShouldMuteByDefault(Environment.GetEnvironmentVariable);

    internal static bool ShouldMuteByDefault(Func<string, string?> getEnvironmentVariable)
    {
        var explicitMute = getEnvironmentVariable(MuteVariable);
        if (explicitMute == "1")
            return true;
        if (explicitMute == "0")
            return false;

        return IsAgentEnvironment(getEnvironmentVariable);
    }

    internal static bool IsAgentEnvironment(Func<string, string?> getEnvironmentVariable)
    {
        foreach (var name in AgentEnvironmentVariables)
        {
            if (!string.IsNullOrWhiteSpace(getEnvironmentVariable(name)))
                return true;
        }
        return false;
    }
}
