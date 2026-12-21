namespace SashimiBoy
{
    public static partial class DayWorldScenario
    {
        // 준석.pdf, encounter #3. Day3 retains the full earlier transcript.
        static DialogueLine[] JunseokDayEight() => new[]
        {
            Say("준석", "솔직히 네가 좀 부럽다.", 2),
            Say("케빈", "뭐가.", 2),
            Say("준석", "아직 한다는 게.", 2),
            Say("케빈", "너는 돈 벌잖아.", 3),
            Say("준석", "너도 돈 벌잖아.", 3),
            Say("케빈", "생선 썰어서.", 3),
            Say("준석", "나는 엑셀 썰어.", 3),
            Think("(직장인의 사시미는 Ctrl, Alt… 뭐 그런 것들이었다.)", 3)
        };

        // 장철수_아저씨.pdf, encounter #4.
        static DialogueLine[] CheolsuDayEight() => new[]
        {
            Say("철수", "공연 한다며.", 4),
            Say("케빈", "그걸 또 사장님이….", 4),
            Say("철수", "몇 시야.", 4),
            Say("케빈", "일곱 시요.", 4),
            Say("철수", "술 팔아?", 4),
            Say("케빈", "아마요.", 4),
            Say("철수", "그럼 간다.", 4),
            Think("(나를 보러 오는 게 아니다.)", 5)
        };

        // 서진.pdf, encounter #3. The parenthetical line is attributed to 케빈.
        static DialogueLine[] SeojinDayEight() => new[]
        {
            Say("서진", "오늘은 뭐 사세요?", 3),
            Say("케빈", "오늘은 안 사요.", 3),
            Say("서진", "…….", 3),
            Say("케빈", "(사실 샀지롱)", 3),
            Say("서진", "나가주세요.", 3),
            Say("케빈", "너무하네.", 3),
            Act("kevin_offers_flyer", "케빈이 공연 전단지를 내민다.", 3),
            Say("케빈", "이거 드릴 겸 왔어요.", 4),
            Act("seojin_takes_flyer", "서진이 받는다.", 4),
            Say("서진", "공연?", 4),
            Say("케빈", "네.", 4),
            Say("서진", "드디어 하시네요.", 4)
        };
    }
}
