using MegaCrit.Sts2.Core.Localization;

namespace RewardAndMapUndo;

/// <summary>Tiny built-in localization (Korean / English).</summary>
internal static class Text
{
    public static bool IsKorean
    {
        get
        {
            try { return LocManager.Instance?.Language == "kor"; }
            catch { return false; }
        }
    }

    private static string T(string ko, string en) => IsKorean ? ko : en;

    // Map arrows
    public static string Undo => T("되돌리기", "Undo");
    public static string Redo => T("다시하기", "Redo");
    public static string Nothing => T("없음", "nothing");

    public static string MapLabel(int act, int floor) =>
        T($"맵 선택 ({act}막 {floor}층)", $"Map path (Act {act}, floor {floor})");

    public static string AncientLabel(int act) =>
        T($"고대의 존재 보상 ({act}막)", $"Ancient reward (Act {act})");

    // Settings -> Input rows
    public static string KeybindUndo => T("보상·맵 되돌리기", "Undo reward/map");
    public static string KeybindRedo => T("보상·맵 다시하기", "Redo reward/map");

    // Mod settings panel
    public static string SettingsTitle => T("Reward And Map Undo 설정", "Reward And Map Undo settings");
    public static string AncientUndoEnabled => T("고대의 존재 보상 되돌리기 사용", "Enable Ancient reward undo");
    public static string MapUndoEnabled => T("맵 이동 되돌리기 사용", "Enable map path undo");
    public static string ShowMapArrows => T("맵 화면에 ◀ ▶ 화살표 버튼 표시", "Show ◀ ▶ arrow buttons on the map");
    public static string ShowAncientArrows => T("고대의 존재 화면에 ◀ ▶ 화살표 버튼 표시 (보상 선택 후)", "Show ◀ ▶ arrow buttons in the Ancient room (after choosing)");
    public static string KeybindHint => T(
        "가장 최근 선택 1개만 되돌리거나 다시할 수 있습니다.\n단축키: 게임 설정 → 입력 화면의 '보상·맵 되돌리기 / 다시하기'에서 원하는 키를 지정하세요.\n(Undo And Restart 모드를 함께 쓴다면 ← → F5 키는 피하세요.)",
        "Only the most recent choice can be undone/redone.\nHotkeys: bind them in Settings → Input ('Undo/Redo reward/map').\n(If you also use Undo And Restart, avoid ← → F5.)");
}
