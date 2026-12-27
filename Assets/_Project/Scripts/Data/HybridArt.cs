using UnityEngine;

namespace SevenDays.Data
{
    // One shared reference set for world pickups, bag, crafting and workbench.
    public sealed class HybridArt : ScriptableObject
    {
        public Texture2D[] textures;
        static HybridArt library;
        readonly System.Collections.Generic.Dictionary<string,Sprite> sprites = new System.Collections.Generic.Dictionary<string,Sprite>();

        public static Texture2D Get(string id)
        {
            if (!library) library = Resources.Load<HybridArt>("HybridArt");
            if (library && library.textures != null)
                foreach (var t in library.textures) if (t && t.name == id) return t;
            return null;
        }

        /// <summary>Hình riêng của một biến thể ("MAT04_A": tinh thể mẫu A màu tím); chưa có thì dùng hình chung của vật phẩm.</summary>
        public static string IdOf(string item, string variant)
        {
            if (string.IsNullOrEmpty(variant)) return item;
            string id = item + "_" + variant;
            return Get(id) ? id : item;
        }

        public static SpriteRenderer Card(Transform parent, string id, float width)
        {
            var tex = Get(id);
            if (!tex) return null;
            if (!library.sprites.TryGetValue(id,out var sprite) || !sprite)
            {
                sprite = Sprite.Create(tex, new Rect(0,0,tex.width,tex.height), new Vector2(.5f,.5f), tex.width, 0, SpriteMeshType.FullRect);
                sprite.name = id;
                library.sprites[id] = sprite;
            }
            var card = new GameObject("Art_" + id);
            card.layer = parent.gameObject.layer;
            card.transform.SetParent(parent,false);
            card.transform.localScale = Vector3.one * width;
            var r = card.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }
    }
}