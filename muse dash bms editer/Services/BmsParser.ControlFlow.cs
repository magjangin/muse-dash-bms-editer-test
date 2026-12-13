using System.Collections.Generic;

namespace bms_editer.Services;

public static partial class BmsParser
{
    // 제어 줄의 낱말만 대문자로. "#IF 1" -> "IF", "#endsw" -> "ENDSW".
    private static string ControlKeyword(string line)
    {
        var end = 1;
        while (end < line.Length && char.IsAsciiLetter(line[end]))
            end++;

        return line.Length > 1 && line[0] == '#' ? line[1..end].ToUpperInvariant() : string.Empty;
    }

    // 조건 블록 안에서 "지금 어느 갈래인가"를 따라간다.
    //
    // #IF 는 갈래 하나를 열고 #ENDIF 가 닫는다. #SWITCH 는 틀만 열고, 그 안의 #CASE·#DEF 가
    // 나올 때마다 **앞 CASE 를 닫고** 새 갈래로 갈아탄다. 예전에는 CASE 마다 갈래를 쌓기만 해서
    // CASE 가 둘 이상이면 #ENDSW 뒤에도 첫 CASE 갈래가 남았다. SWITCH 뒤의 노트가 전부 그 갈래로
    // 읽혀, SWITCH 를 사이에 둔 홀드 짝이 끊겼다(짝은 갈래별로 따로 센다).
    private sealed class BranchTracker
    {
        private readonly Stack<(bool IsSwitch, int BranchId)> _frames = new();
        private int _nextBranchId = 1;

        // 지금 줄이 들어 있는 갈래. 0 은 블록 밖.
        public int Current => _frames.Count > 0 ? _frames.Peek().BranchId : 0;

        // 제어 줄이면 갈래를 옮기고 true. 헤더를 읽는 1단계와 채보를 읽는 2단계가 같은 규칙을 쓴다.
        public bool TryAdvance(string line)
        {
            // 제어어의 첫 글자가 아니면 정규식을 돌리지 않는다. 헤더의 대부분인 #WAVxx 가 여기서 걸러진다.
            if (line.Length < 2 || char.ToUpperInvariant(line[1]) is not ('R' or 'S' or 'E' or 'I' or 'C' or 'D'))
                return false;

            if (!ControlFlowRegex().IsMatch(line))
                return false;

            Apply(ControlKeyword(line));
            return true;
        }

        private void Apply(string keyword)
        {
            switch (keyword)
            {
                case "IF":
                    _frames.Push((false, _nextBranchId++));
                    break;

                case "ELSEIF" or "ELSE" when _frames.Count > 0 && !_frames.Peek().IsSwitch:
                    _frames.Pop();
                    _frames.Push((false, _nextBranchId++));
                    break;

                case "ENDIF" when _frames.Count > 0 && !_frames.Peek().IsSwitch:
                    _frames.Pop();
                    break;

                // CASE 가 나오기 전까지는 바깥 갈래 그대로다.
                case "SWITCH" or "SETSWITCH":
                    _frames.Push((true, Current));
                    break;

                // 앞 CASE(또는 SWITCH 틀)를 닫고 새 갈래를 연다. 닫히지 않은 #IF 가 남아 있으면 같이 닫는다.
                case "CASE" or "DEF":
                    PopThroughSwitch();
                    _frames.Push((true, _nextBranchId++));
                    break;

                case "ENDSW":
                    PopThroughSwitch();
                    break;
            }
        }

        private void PopThroughSwitch()
        {
            while (_frames.Count > 0)
            {
                if (_frames.Pop().IsSwitch)
                    return;
            }
        }
    }
}
