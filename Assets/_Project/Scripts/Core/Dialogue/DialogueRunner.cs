using System.Collections.Generic;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>Trạng thái hội thoại cho UI (chỉ đọc).</summary>
    public sealed class DialogueState
    {
        public bool Visible;
        public string Speaker = string.Empty;
        public string Text = string.Empty;
        public readonly List<string> Choices = new List<string>();
        public int Selected;
        public bool CanClose;     // nút kết thúc: bấm bất kỳ để đóng
    }

    /// <summary>
    /// Máy chạy hội thoại (thuần C#, GDD §8.1–8.2): vào nút → áp hiệu ứng một lần theo cờ (idempotent) → liệt kê lựa chọn hợp lệ
    /// theo cờ tiến trình. Mọi nút nhánh tự có "Tôi muốn hỏi chuyện khác", "Quay lại", "Cảm ơn, tôi phải đi rồi" (trừ menu gốc/thoát).
    /// Không lưu trạng thái giữa chừng: thoát giữa chừng không mất tiến độ vì hiệu ứng là cờ.
    /// </summary>
    public sealed class DialogueRunner
    {
        public const string OtherText = "Tôi muốn hỏi chuyện khác";
        public const string BackText = "Quay lại";
        public const string ThanksText = "Cảm ơn, tôi phải đi rồi";

        enum Kind { Node, Other, Back, Exit }
        struct Opt { public Kind Kind; public string Next; public string Text; }

        readonly WorldState _world;
        readonly KnowledgeState _knowledge;
        readonly List<Opt> _options = new List<Opt>();

        DialogueDefinition _def;
        DialogueNode _node;

        public bool Active { get; private set; }
        public string NpcId => _def != null ? _def.NpcId : string.Empty;
        public string Speaker => _def != null ? _def.SpeakerName : string.Empty;
        public string Text => Active ? _node.text ?? string.Empty : string.Empty;
        public bool IsFinished => Active && _node.isExit;
        public IReadOnlyList<string> ChoiceTexts
        {
            get { var l = new List<string>(); foreach (var o in _options) l.Add(o.Text); return l; }
        }

        public DialogueRunner(WorldState world, KnowledgeState knowledge) { _world = world; _knowledge = knowledge; }

        public bool Begin(DialogueDefinition def)
        {
            if (def == null || Active) return false;
            _def = def;
            bool met = !string.IsNullOrEmpty(def.MetFlag) && _world.IsSet(new FlagId(def.MetFlag));
            string start = met || string.IsNullOrEmpty(def.FirstNode) ? def.MenuNode : def.FirstNode;
            if (!def.TryGetNode(start, out _)) return false;
            Active = true;
            Enter(start);
            return true;
        }

        public void Choose(int index)
        {
            if (!Active || _node.isExit || index < 0 || index >= _options.Count) return;
            var o = _options[index];
            switch (o.Kind)
            {
                case Kind.Node: Enter(o.Next); break;
                case Kind.Other: Enter(_def.MenuNode); break;
                case Kind.Back: Enter(string.IsNullOrEmpty(_node.parent) ? _def.MenuNode : _node.parent); break;
                case Kind.Exit: Enter(_def.ExitNode); break;
            }
        }

        public void End()
        {
            Active = false; _def = null; _options.Clear();
        }

        void Enter(string id)
        {
            if (!_def.TryGetNode(id, out _node)) { End(); return; }
            // Hiệu ứng: cờ/manh mối bật một lần (Set idempotent); vào lại không cộng thêm.
            if (_node.unlockClues != null) foreach (var c in _node.unlockClues) _knowledge.Learn(new ClueId(c));
            if (_node.setFlags != null) foreach (var f in _node.setFlags) _world.Set(new FlagId(f));
            if (!string.IsNullOrEmpty(_def.MetFlag)) _world.Set(new FlagId(_def.MetFlag));
            Rebuild();
        }

        void Rebuild()
        {
            _options.Clear();
            if (_node.isExit) return;
            if (_node.choices != null)
                foreach (var c in _node.choices)
                    if (Visible(c)) _options.Add(new Opt { Kind = Kind.Node, Next = c.next, Text = c.text });
            if (!_node.isMenu)
            {
                _options.Add(new Opt { Kind = Kind.Other, Text = OtherText });
                if (!string.IsNullOrEmpty(_node.parent) && _node.parent != _def.MenuNode)
                    _options.Add(new Opt { Kind = Kind.Back, Text = BackText });
                _options.Add(new Opt { Kind = Kind.Exit, Text = ThanksText });
            }
            else _options.Add(new Opt { Kind = Kind.Exit, Text = ThanksText });
        }

        bool Visible(DialogueChoice c)
        {
            if (c.requireFlags != null) foreach (var f in c.requireFlags) if (!_world.IsSet(new FlagId(f))) return false;
            if (c.hideIfFlags != null) foreach (var f in c.hideIfFlags) if (_world.IsSet(new FlagId(f))) return false;
            return true;
        }

        public void Fill(DialogueState s)
        {
            s.Visible = Active;
            s.Selected = 0;
            s.Speaker = Speaker; s.Text = Text; s.CanClose = IsFinished;
            s.Choices.Clear();
            foreach (var o in _options) s.Choices.Add(o.Text);
        }
    }

    /// <summary>Nhiệm vụ Q01–Q12 dẫn xuất từ cờ gốc (không lưu trạng thái riêng): chưa nhận / đang làm / xong.</summary>
    public enum QuestStatus { Hidden, InProgress, Completed }

    public static class QuestRules
    {
        public static QuestStatus StatusOf(WorldState w, string questId)
        {
            if (w.IsSet(new FlagId(questId + "_Completed"))) return QuestStatus.Completed;
            if (w.IsSet(new FlagId(questId + "_Accepted"))) return QuestStatus.InProgress;
            return QuestStatus.Hidden;
        }
    }

    /// <summary>Hoàn thành Q04 khi đọc đúng BOOK01 (GDD §3.4: hỏi Rowan, đến giá B2, đọc BOOK01; không bắt buộc hỏi trước).</summary>
    public sealed class QuestBinder : System.IDisposable
    {
        readonly System.IDisposable _sub;
        public QuestBinder(EventBus bus, WorldState world)
        {
            _sub = bus.Subscribe<BookRead>(e => { if (e.Book.Value == "BOOK01") world.Set(new FlagId("Q04_Completed")); });
        }
        public void Dispose() => _sub.Dispose();
    }
}
