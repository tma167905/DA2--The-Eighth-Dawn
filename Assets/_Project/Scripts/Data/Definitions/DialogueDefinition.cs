using System;
using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>Một lựa chọn của người chơi (GDD §8.2: Choices[], NextDialogueID, Conditions[]).</summary>
    [Serializable]
    public struct DialogueChoice
    {
        public string text;
        public string next;                 // NextDialogueID
        public string[] requireFlags;       // chỉ hiện khi TẤT CẢ cờ này đã bật (theo tiến trình)
        public string[] hideIfFlags;        // ẩn khi BẤT KỲ cờ này đã bật
    }

    /// <summary>Một nút hội thoại (DialogueID, NPCID, Text, UnlockClueID, Action, IsExit).</summary>
    [Serializable]
    public struct DialogueNode
    {
        public string id;
        public string parent;               // nút "Quay lại" trỏ về đây ("" = nút gốc/menu)
        public string text;                 // lời NPC (có thể kèm lời Casper, ngăn bằng \n)
        public bool isMenu;                 // menu gốc: không tự thêm "Hỏi chuyện khác/Quay lại"
        public bool isExit;                 // kết thúc: hiện lời tạm biệt rồi đóng
        public DialogueChoice[] choices;
        public string[] unlockClues;        // CLxx → KnowledgeState.Learn khi vào nút
        public string[] setFlags;           // cờ tiến trình (nhận Q04, A03Discovered, cờ Chuyện riêng…)
    }

    /// <summary>
    /// Cây hội thoại của một NPC (S6.4, GDD §8). Dữ liệu thiết kế bất biến; trạng thái (đã gặp, nhiệm vụ…) là cờ WorldState.
    /// </summary>
    [CreateAssetMenu(menuName = "SevenDays/Dialogue", fileName = "Dialogue_")]
    public sealed class DialogueDefinition : Definition
    {
        [SerializeField] string npcId = "";
        [SerializeField] string speakerName = "";
        [SerializeField] string metFlag = "";         // đã gặp lần đầu (FirstMeeting → Available)
        [SerializeField] string firstNode = "";       // nút vào lần đầu
        [SerializeField] string menuNode = "menu";    // nút vào các lần sau
        [SerializeField] string exitNode = "bye";
        [SerializeField] DialogueNode[] nodes = new DialogueNode[0];

        public string NpcId => npcId;
        public string SpeakerName => speakerName;
        public string MetFlag => metFlag;
        public string FirstNode => firstNode;
        public string MenuNode => menuNode;
        public string ExitNode => exitNode;
        public DialogueNode[] Nodes => nodes ?? new DialogueNode[0];

        public bool TryGetNode(string nodeId, out DialogueNode node)
        {
            foreach (var n in Nodes) if (n.id == nodeId) { node = n; return true; }
            node = default; return false;
        }

#if UNITY_EDITOR
        /// <summary>Chỉ dùng bởi builder trong Editor để nạp dữ liệu.</summary>
        public void EditorSet(string id, string npc, string speaker, string met, string first, DialogueNode[] list)
        {
            var so = new UnityEditor.SerializedObject(this);
            so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            npcId = npc; speakerName = speaker; metFlag = met; firstNode = first; nodes = list;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
