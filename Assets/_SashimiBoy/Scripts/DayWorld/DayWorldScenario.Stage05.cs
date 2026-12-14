namespace SashimiBoy
{
    public static partial class DayWorldScenario
    {
        // 윤재훈.pdf, encounter #2, pp. 2–3. The colleague speaks twice.
        static DialogueLine[] JaehoonDayFive() => new[]
        {
            Act("jaehoon_enters", "재훈이 회사 사람들과 횟집에 들어온다.", 2),
            Act("jaehoon_suit", "정장을 입고 있다.", 2),
            Act("jaehoon_eye_contact", "케빈과 눈이 마주친다.", 2),
            Say("재훈", "어?", 2),
            Say("케빈", "……어서 오세요.", 3),
            Say("재훈", "여기서 일하는구나.", 3),
            Think("(그래. 직접 확인하니 만족스럽냐.)", 3),
            Say("재훈 동료", "아는 분이에요?", 3),
            Say("재훈", "예전에 같이 일했어요.", 3),
            Say("재훈 동료", "아~", 3),
            Act("jaehoon_menu", "재훈이 메뉴판을 본다.", 3),
            Say("재훈", "여기 제일 비싼 게 뭐야?", 3)
        };

        // 준석.pdf, encounter #2, p. 2.
        static DialogueLine[] JunseokDayFive() => new[]
        {
            Say("준석", "야. 보낸 거 들어봤다.", 2),
            Say("케빈", "그 말 하러 여기까지 왔냐.", 2),
            Say("준석", "도입부가 좀 구린데.", 2),
            Say("준석", "옛날 너 같다.", 2),
            Say("케빈", "그게 뭔데.", 2),
            Say("준석", "멋있어 보이려고 하는 거.", 2),
            Act("kevin_quiet", "케빈이 말이 없어진다.", 2),
            Say("준석", "너 원래 웃긴 놈이잖아.", 2),
            Say("준석", "그냥 너처럼 해.", 2)
        };
    }
}
