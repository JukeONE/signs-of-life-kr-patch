// skin2.py + make4.py가 생성한 좌표 (skin.png 기준 픽셀) — 버튼 4개: 설치/복원/폴더/닫기
using System.Drawing;
static class Skin {
  public const int Width = 548, Height = 942;
  public static readonly Rectangle Screen = new Rectangle(145, 390, 255, 367);
  public static readonly Rectangle[] Buttons = {
    new Rectangle(155, 830, 50, 50),
    new Rectangle(219, 830, 50, 50),
    new Rectangle(283, 830, 50, 50),
    new Rectangle(347, 830, 50, 50),
  };
  public static readonly Rectangle[] Faces = {
    new Rectangle(160, 835, 40, 40),
    new Rectangle(224, 835, 40, 40),
    new Rectangle(288, 835, 40, 40),
    new Rectangle(352, 835, 40, 40),
  };
  public static readonly Point[] Leds = {
    new Point(179, 809),
    new Point(243, 809),
    new Point(307, 809),
    new Point(371, 809),
  };
}
