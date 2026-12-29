using UnityEngine;

namespace FullPower
{
    // IMGUI draws in logical pixels. Each list keeps its own position across
    // tab changes, and only visible rows take part in input and painting.
    internal sealed class PanelScroll
    {
        const int Hint = 0x1a5840;
        float offset;
        float drag;
        float height;
        public float Width { get; private set; }

        public void Reset() => offset = 0f;

        public void Reveal(int index, float rowHeight, float available)
        {
            if (index < 0) return;
            float y = index * rowHeight;
            if (y < offset) offset = y;
            else if (y + rowHeight > offset + available)
            {
                // Jump to the beginning of a row so a linked item never opens
                // with the top label cut off. Manual scrolling stays continuous.
                int rows = Mathf.Max(1, Mathf.FloorToInt(available / rowHeight));
                offset = Mathf.Max(0, index + 1 - rows) * rowHeight;
            }
        }

        public int First(float rowHeight) => Mathf.Max(0, Mathf.FloorToInt(offset / rowHeight));
        public int Last(float rowHeight, int count) => Mathf.Min(count, Mathf.CeilToInt((offset + height) / rowHeight));
        public float Y(int index, float rowHeight) => index * rowHeight - offset;

        public void Begin(Rect area, float contentHeight, Color track, Color handle)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(Hint, FocusType.Passive, area);
            height = area.height;
            float max = Mathf.Max(0f, contentHeight - height);
            offset = Mathf.Clamp(offset, 0, max);
            Width = area.width;
            if (max > 0)
            {
                Width -= 14f;
                float length = Mathf.Clamp(height * height / contentHeight, Mathf.Min(28f, height / 2), height);
                float travel = height - length;
                Rect rail = new Rect(area.xMax - 13, area.y, 13, height);
                float top = area.y + travel * offset / max;
                bool over = rail.Contains(e.mousePosition);
                bool grabbed = GUIUtility.hotControl == id;
                float mouseY = e.mousePosition.y;
                switch (e.GetTypeForControl(id))
                {
                    case EventType.ScrollWheel when area.Contains(e.mousePosition):
                        offset = Mathf.Clamp(offset + e.delta.y * 18f, 0, max);
                        e.Use();
                        break;
                    case EventType.MouseDown when over && e.button == 0:
                        GUIUtility.hotControl = id;
                        drag = mouseY >= top && mouseY < top + length ? mouseY - top : length * .5f;
                        offset = Mathf.Clamp01((mouseY - area.y - drag) / travel) * max;
                        e.Use();
                        break;
                    case EventType.MouseDrag when grabbed:
                        offset = Mathf.Clamp01((mouseY - area.y - drag) / travel) * max;
                        e.Use();
                        break;
                    case EventType.MouseUp when grabbed:
                        GUIUtility.hotControl = 0;
                        e.Use();
                        break;
                    case EventType.Repaint:
                        var old = GUI.color;
                        GUI.color = track;
                        GUI.DrawTexture(new Rect(rail.x + 6, rail.y, 3, rail.height), Texture2D.whiteTexture);
                        GUI.color = over || grabbed ? handle : Color.Lerp(track, handle, .7f);
                        float width = over || grabbed ? 7 : 4;
                        GUI.DrawTexture(new Rect(rail.x + 7 - width / 2, top, width, length), Texture2D.whiteTexture);
                        GUI.color = old;
                        break;
                }
            }
            else if (GUIUtility.hotControl == id) GUIUtility.hotControl = 0;
            GUI.BeginGroup(new Rect(area.x, area.y, Width, height));
        }

        public void End() => GUI.EndGroup();
    }
}
