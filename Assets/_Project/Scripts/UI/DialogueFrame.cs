using System.Collections.Generic;
using UnityEngine;

namespace SevenDays.UI
{
    /// <summary>
    /// Khung thoại dùng chung (IMGUI): nền kem viền đồng (Resources/UI/DialogueFrame) cắt 9 mảnh để co giãn,
    /// và bảng tên xanh (Resources/UI/NamePlate) đè lên mép trên bên trái. Dùng cho hội thoại NPC, đối chất, bảng khởi động và thoại ngắn.
    /// Kích thước tính theo màn chuẩn 1280×720 rồi nhân theo chiều cao màn thật: chữ thoại cỡ 20, lựa chọn 19.
    /// </summary>
    public static class DialogueFrame
    {
        public static readonly Color Ink = new Color32(0x4B, 0x3A, 0x2A, 0xFF);        // chữ thoại
        public static readonly Color Hint = new Color32(0x8A, 0x5A, 0x34, 0xFF);       // dòng phím
        public static readonly Color NameColor = new Color32(0xF5, 0xE6, 0xC8, 0xFF);  // chữ trên bảng tên

        const float RefHeight = 720f;
        const int BodySize = 20, ChoiceSize = 19, HintSize = 16, NameSize = 20, SmallNameSize = 15;
        /// <summary>Cỡ chữ thông báo (thoại ngắn, nhắc việc) — to hơn thoại thường để dễ đọc.</summary>
        public const int NoticeSize = 20;
        const float PlateRef = 36f, SmallPlateRef = 27f, PadXRef = 34f, PadTopRef = 22f, PadBottomRef = 18f;

        /// <summary>Hệ số phóng so với màn 1280×720.</summary>
        public static float Scale => Mathf.Max(0.75f, Screen.height / RefHeight);

        static Texture2D _frame, _plate;
        static GUIStyle _frameStyle, _plateStyle, _name, _body, _choice, _hint;
        static float _styledFor = -1f;

        static readonly string[] Speakers = { "Casper", "Nolan", "Rowan", "Felix" };

        static bool Ensure()
        {
            if (_frameStyle == null)
            {
                _frame = Resources.Load<Texture2D>("UI/DialogueFrame");
                _plate = Resources.Load<Texture2D>("UI/NamePlate");
                _frameStyle = new GUIStyle { normal = { background = _frame }, border = new RectOffset(50, 50, 50, 50) };
                _plateStyle = new GUIStyle { normal = { background = _plate }, border = new RectOffset(44, 44, 0, 0) };
                _name = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = NameColor }, hover = { textColor = NameColor } };
                _body = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft, normal = { textColor = Ink }, hover = { textColor = Ink }, richText = false };
                _choice = new GUIStyle(_body);
                _hint = new GUIStyle(_body) { alignment = TextAnchor.MiddleRight, normal = { textColor = Hint }, hover = { textColor = Hint } };
            }
            float s = Scale;
            if (!Mathf.Approximately(s, _styledFor))
            {
                _styledFor = s;
                _body.fontSize = Mathf.RoundToInt(BodySize * s);
                _choice.fontSize = Mathf.RoundToInt(ChoiceSize * s);
                _hint.fontSize = Mathf.RoundToInt(HintSize * s);
                _name.fontSize = Mathf.RoundToInt(NameSize * s);
            }
            return _frame != null;
        }

        /// <summary>Bề rộng khung trên màn thật: tối đa refWidth (đơn vị màn 1280×720), chừa lề hai bên.</summary>
        public static float Width(float refWidth) => Mathf.Min(Screen.width - 40f * Scale, refWidth * Scale);

        /// <summary>Chiều cao bảng tên trên màn thật (để nơi gọi chừa chỗ phía trên khung).</summary>
        public static float PlateHeight => PlateRef * Scale;

        /// <summary>Tách "Tên: lời" ở đầu câu khi tên là nhân vật đã biết. Trả về lời còn lại; speaker rỗng nếu không có.</summary>
        public static string SplitSpeaker(string text, out string speaker)
        {
            speaker = string.Empty;
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            foreach (var s in Speakers)
                if (text.StartsWith(s + ": ")) { speaker = s; return text.Substring(s.Length + 2); }
            return text;
        }

        /// <summary>Bỏ "Tên: " ở đầu lời khi trùng với tên đã hiện trên bảng.</summary>
        public static string StripLeadingName(string text, string speaker)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(speaker)) return text ?? string.Empty;
            return text.StartsWith(speaker + ": ") ? text.Substring(speaker.Length + 2) : text;
        }

        /// <summary>Chiều cao khung (màn thật) cần để chứa lời, các lựa chọn và dòng phím ở bề rộng cho trước.</summary>
        public static float Height(float width, string body, IList<string> choices, string hint, int bodySize = BodySize)
        {
            if (!Ensure()) return 0f;
            _body.fontSize = Mathf.RoundToInt(bodySize * Scale);
            float s = Scale, inner = width - PadXRef * 2f * s;
            float h = PadTopRef * s + _body.CalcHeight(new GUIContent(body ?? string.Empty), inner);
            if (choices != null && choices.Count > 0)
            {
                h += 6f * s;
                for (int i = 0; i < choices.Count; i++) h += _choice.CalcHeight(new GUIContent(ChoiceText(i, choices[i])), inner) + 2f * s;
            }
            if (!string.IsNullOrEmpty(hint)) h += 24f * s;
            return Mathf.Max(96f * s, h + PadBottomRef * s);
        }

        /// <summary>Vẽ khung thoại trong rect (màn thật); bảng tên nằm đè mép trên. Không có ảnh thì trả false để nơi gọi vẽ kiểu cũ.</summary>
        public static bool Draw(Rect r, string speaker, string body, IList<string> choices, string hint, int selected = -1, int bodySize = BodySize)
        {
            if (!Ensure()) return false;
            _body.fontSize = Mathf.RoundToInt(bodySize * Scale);
            float s = Scale;
            Frame(r, _frameStyle);
            if (!string.IsNullOrEmpty(speaker)) Plate(new Vector2(r.x + 18f * s, r.y - PlateHeight * 0.55f), speaker);

            float padX = PadXRef * s, inner = r.width - padX * 2f, x = r.x + padX, y = r.y + PadTopRef * s;
            var content = new GUIContent(body ?? string.Empty);
            float bh = _body.CalcHeight(content, inner);
            GUI.Label(new Rect(x, y, inner, bh), content, _body);
            y += bh;
            if (choices != null && choices.Count > 0)
            {
                y += 6f * s;
                for (int i = 0; i < choices.Count; i++)
                {
                    var c = new GUIContent(ChoiceText(i, choices[i]));
                    float ch = _choice.CalcHeight(c, inner);
                    if (i == selected)
                    {
                        var color = GUI.color;
                        GUI.color = new Color(0.76f, 0.49f, 0.12f, 0.29f);
                        GUI.DrawTexture(new Rect(x - 4f * s, y, inner + 8f * s, ch), Texture2D.whiteTexture);
                        GUI.color = color;
                        GUI.Label(new Rect(x - 20f * s, y, 20f * s, ch), ">", _choice);
                    }
                    GUI.Label(new Rect(x, y, inner, ch), c, _choice);
                    y += ch + 2f * s;
                }
            }
            if (!string.IsNullOrEmpty(hint)) GUI.Label(new Rect(x, r.yMax - PadBottomRef * s - 20f * s, inner, 22f * s), hint, _hint);
            return true;
        }

        /// <summary>Bảng tên co theo độ dài tên.</summary>
        public static void Plate(Vector2 topLeft, string name)
        {
            if (!Ensure() || _plate == null) return;
            float s = Scale;
            var content = new GUIContent(name);
            float w = Mathf.Max(120f * s, _name.CalcSize(content).x + 64f * s);
            var r = new Rect(topLeft.x, topLeft.y, w, PlateHeight);
            Frame(r, _plateStyle);
            GUI.Label(r, content, _name);
        }

        /// <summary>Bảng tên nhỏ đặt giữa điểm cho trước (màn thật), dùng cho tên nổi trên đầu nhân vật.</summary>
        public static void SmallPlate(Vector2 center, string name, float alpha)
        {
            if (!Ensure() || _plate == null) return;
            float s = Scale;
            int full = _name.fontSize;
            _name.fontSize = Mathf.RoundToInt(SmallNameSize * s);
            var content = new GUIContent(name);
            float w = _name.CalcSize(content).x + 48f * s, h = SmallPlateRef * s;
            var r = new Rect(Mathf.Round(center.x - w * 0.5f), Mathf.Round(center.y - h * 0.5f), Mathf.Round(w), Mathf.Round(h));
            var color = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Frame(r, _plateStyle, SmallPlateRef / PlateRef);
            GUI.Label(r, content, _name);
            GUI.color = color;
            _name.fontSize = full;
        }

        /// <summary>Viền ảnh vẽ đúng cỡ gốc ở màn 1080; màn khác phóng/thu cả viền để đinh góc không đè lên chữ.</summary>
        static void Frame(Rect r, GUIStyle style, float shrink = 1f)
        {
            float k = Scale / 1.5f * shrink;
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.Scale(new Vector3(k, k, 1f));
            GUI.Box(new Rect(r.x / k, r.y / k, r.width / k, r.height / k), GUIContent.none, style);
            GUI.matrix = m;
        }

        static string ChoiceText(int i, string text) => $"{i + 1}.  {text}";
    }
}
