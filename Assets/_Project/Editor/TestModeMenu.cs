using SevenDays.Presentation;
using UnityEditor;

namespace SevenDays.EditorTools
{
    /// <summary>Bật/tắt chế độ thử "luôn đủ vật liệu" (chỉ trong Unity, xem <see cref="DevCheats.TopUp"/>).</summary>
    static class TestModeMenu
    {
        const string Path = "SevenDays/Thử nghiệm/Luôn đủ vật liệu";

        [MenuItem(Path)]
        static void Toggle() => EditorPrefs.SetBool(DevCheats.FreeMaterialsKey, !EditorPrefs.GetBool(DevCheats.FreeMaterialsKey, false));

        [MenuItem(Path, true)]
        static bool ShowTick()
        {
            Menu.SetChecked(Path, EditorPrefs.GetBool(DevCheats.FreeMaterialsKey, false));
            return true;
        }
    }
}
