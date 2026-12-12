using System;

namespace bms_editer.Services;

// 장치로 나가는 소리를 통째로 끄는 스위치. 테스트와 자동 실행용이고, 앱 화면에는 없다.
//
// 장치는 그대로 열고 버퍼도 그대로 흘려보내되 내용만 무음으로 바꾼다. 장치를 아예 안 열면 재생 위치·완료 신호를
// 보는 테스트가 아무것도 확인하지 못한다. 사용자 음량(0%)과 달리 믹서 계산에는 손대지 않는다.
internal static class AudioOutput
{
    public const string MuteVariable = "BMSEDITER_MUTE";

    // 테스트 어셈블리는 시작할 때 켠다. 앱은 환경 변수 BMSEDITER_MUTE=1 로 켠다.
    public static volatile bool Muted = Environment.GetEnvironmentVariable(MuteVariable) == "1";
}
