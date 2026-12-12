namespace bms_editer.Services;

// 앞으로 나아가야 할 값이 얼마나 오래 제자리인지 본다.
//
// waveOut 은 장치가 응답을 멈춰도(절전 복귀·헤드셋 분리·드라이버 재시작) 오류를 돌려주지 않을 때가 있다.
// 버퍼 완료 신호가 영영 오지 않거나 재생 위치가 얼어붙을 뿐이라, 시간을 재는 것 말고는 알 길이 없다.
internal sealed class StallDetector(long thresholdMilliseconds)
{
    private double? _last;
    private long _since;

    // progress 가 그대로인 채 문턱을 넘었으면 true. 값이 바뀌면 그때부터 다시 잰다.
    public bool Update(double progress, long nowMilliseconds)
    {
        if (_last != progress)
        {
            _last = progress;
            _since = nowMilliseconds;
            return false;
        }

        return nowMilliseconds - _since >= thresholdMilliseconds;
    }

    public void Reset() => _last = null;
}
