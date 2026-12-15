namespace SashimiBoy
{
    public static partial class DayWorldScenario
    {
        // 성호.pdf, encounter #3.
        static DialogueLine[] SeonghoDaySeven() => new[]
        {
            Say("성호", "케빈 나다. 곡 냈냐?", 3),
            Say("케빈", "어 형. 냈죠.", 3),
            Say("성호", "잘했다.", 3),
            Say("케빈", "뭐가요?", 3),
            Say("성호", "했잖아.", 3),
            Say("성호", "뭐든 한 놈이 안 한 놈보다 위야.", 3)
        };

        // 윤재훈.pdf, encounter #3.
        static DialogueLine[] JaehoonDaySeven() => new[]
        {
            Say("재훈", "어 케빈 퇴근하냐.", 3),
            Say("케빈", "어 재훈아. 퇴근한다.", 3),
            Act("jaehoon_pause", "(잠깐 정적)", 3),
            Say("재훈", "근데 너 진짜 음악 계속 할 거야?", 3),
            Say("케빈", "어.", 3),
            Say("재훈", "너도 독하다.", 3),
            Say("케빈", "왜.", 3),
            Say("재훈", "나는 솔직히 예전에 같이 알바할 때\n그냥 빨리 거기서 벗어나고 싶었거든.", 4),
            Say("재훈", "그래서 취업한 거고.", 4),
            Say("재훈", "넌 아직도 뭔가 다른 데를 보고 있는 것 같아서.", 4),
            Think("(칭찬인가?)", 4),
            Say("재훈", "물론 현실적으로는 내가 훨씬 잘 살지만.", 4),
            Think("(죽이고 싶다.)", 4)
        };

        // 서진.pdf, encounter #2.
        static DialogueLine[] SeojinDaySeven() => new[]
        {
            Say("서진", "이번에는 케이블이네요.", 2),
            Say("케빈", "네.", 2),
            Say("서진", "녹음하시려나 봐요.", 2),
            Say("케빈", "네.", 2),
            Say("서진", "처음 왔을 땐 헤드폰 하나 사는데도 죽을 것 같아 하셨는데.", 2),
            Say("케빈", "지금도 죽을 것 같아요.", 2),
            Say("서진", "표정이 좀 다릅니다.", 3),
            Say("케빈", "어떻게요?", 3),
            Say("서진", "예전에는\n“이거 사도 되나”였고.", 3),
            Say("서진", "지금은\n“이걸로 뭘 하지” 같은 얼굴이에요.", 3),
            Say("케빈", "그런가요.", 3),
            Say("서진", "그래도 할부는 하시지.", 3),
            Say("케빈", "…", 3)
        };
    }
}
