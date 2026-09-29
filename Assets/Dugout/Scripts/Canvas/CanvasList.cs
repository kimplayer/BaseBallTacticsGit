using System.Collections.Generic;
using UnityEngine;

namespace Dugout
{
    public sealed class CanvasList : MonoBehaviour
    {
        [Tooltip("반복 항목의 모양은 이 프리팹을 편집하세요. 기존 자식은 재사용되며 직접 추가한 장식은 제거하지 않습니다.")]
        public CanvasCard itemPrefab;
        public List<CanvasCard> items = new List<CanvasCard>();
        int cursor;
        public void Begin() { cursor = 0; }
        public CanvasCard Add(string title, string body, string detail = "", bool selected = false)
        {
            while (cursor >= items.Count) items.Add(Instantiate(itemPrefab, transform));
            if (items[cursor] == null) items[cursor] = Instantiate(itemPrefab, transform);
            var card = items[cursor++]; card.gameObject.SetActive(true);
            card.Bind(title, body, detail, selected);
            return card;
        }
        public void End()
        {
            for (int i = cursor; i < items.Count; i++) if (items[i] != null) items[i].gameObject.SetActive(false);
        }
    }
}
