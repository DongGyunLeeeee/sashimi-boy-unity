namespace SashimiBoy
{
    // Stage4 encounter text from the supplied character PDFs; the encounter schedule is owned by Issue #90.
    // Source headings, character biographies and page footers are not dialogue.
    public static partial class DayWorldScenario
    {
        // PDF: 7da531c4-fb05-4f21-88f7-49f7e0df1fd9_성호.pdf; source pages 2-3.
        // SHA-256: a26b381ef64fed2371f0ee59f29c884e489916663dc1f16ded44dac79ddc5654.
        private static DialogueLine[] SeonghoDayFour()
        {
            return new[]
            {
                Say("성호", "케빈 나 회 포장하러 왔다.", 2),
                Say("성호", "너 래퍼 한다며.", 2),
                Say("케빈", "래퍼를 ‘한다ʼ는 게 뭔데요.", 2),
                Say("성호", "랩 하는 거.", 2),
                Say("케빈", "맞긴 하네요.", 2),
                Say("성호", "곡 몇 개 냈냐.", 2),
                Say("케빈", "아직 제대로 낸 건….", 2),
                Say("성호", "음… 그럼 래퍼 준비생이네.", 2),
                Think("(정확해서 더 열받는다.)", 2),
                Say("성호", "나는 배달기사다.", 2),
                Say("케빈", "네.", 2),
                Say("성호", "왜냐하면 오늘도 배달했으니까.", 2),
                Act("kevin_quiet", "케빈이 조용해진다.", 2),
                Say("성호", "래퍼면 오늘 랩 해.", 2),
                Act("motorcycle_depart", "오토바이를 타고 떠난다.", 3),
                Think("(헛소리인 줄 알았는데 왜 데미지가 들어오지.)", 3)
            };
        }

        // PDF: 4fc18d73-4ae7-4e08-ace2-30e24cc11098_민재.pdf; source pages 2-3.
        // SHA-256: 3f631d54b7fabe93fd49ee7ec4e603e6c7f4b37ad89d5556ba1e20c30a77aef1.
        private static DialogueLine[] MinjaeDayFour()
        {
            return new[]
            {
                Say("민재", "케빈 그때 보낸 곡 들어봤다.", 2),
                Say("케빈", "어 민재 어땠냐.", 2),
                Say("민재", "솔직히 말해도 돼?", 2),
                Say("케빈", "어.", 2),
                Say("민재", "아니다\n친구를 잃고 싶지 않아.", 2),
                Think("(이미 잃었다.)", 2),
                Say("민재", "근데 훅은 계속 생각남.", 2),
                Say("케빈", "진짜?", 2),
                Say("민재", "응. 짜증나게.", 3),
                Think("(최고의 평가를 받았다.)", 3)
            };
        }

        // PDF: ac017018-f17b-4d41-abf9-f01190ecfab4_박미숙.pdf; source pages 2-3.
        // SHA-256: 766a9ab86124185676e8e157e3fff85c3e49d91738af43b6f640804cafe1a547.
        // The PDF omits the second-encounter heading; this block runs from "케빈아!" to the line before "조우 3".
        private static DialogueLine[] MisukDayFour()
        {
            return new[]
            {
                Say("미숙", "케빈아!", 2),
                Say("케빈", "으악.", 2),
                Say("미숙", "왜 사람 보고 놀라.", 2),
                Think("(새벽 한 시에 쓰레기봉투 들고 계시면 누구든 놀랍니다.)", 2),
                Say("미숙", "요즘 밤마다 쿵쿵거리던데.", 3),
                Say("케빈", "죄송해요. 비트 만들고 있어서….", 3),
                Say("미숙", "네가 만드는 거였어?", 3),
                Say("케빈", "네.", 3),
                Say("미숙", "난 윗집 세탁기 고장 난 줄 알았지.", 3),
                Think("(808 베이스가 통돌이 세탁기로 판정됐다.)", 3),
                Say("미숙", "근데 저번에 그 둥둥둥 하는 건 괜찮더라.", 3),
                Say("케빈", "진짜요?", 3),
                Say("미숙", "응. 빨래 개는데 박자가 맞더라고.", 3),
                Think("(첫 번째 청취자를 확보했다.)", 3)
            };
        }
    }
}
