using UnityEngine;

namespace SilksongCollectibleMap
{
    public sealed partial class SilkWarp
    {
        private Vector2 center, player, previousMouse, pointer;
        private bool hasPlayer, keyboardAim, valid;
        private int panButton = -1;
        private float zoom;
        private Destination hovered;
        private GUIStyle label;
        private Font chinese;
        private static readonly Color Gold = new Color(1f, 0.84f, 0.46f);
        private static readonly Color Cyan = new Color(0.36f, 1f, 0.93f);
        private static readonly Color Ink = new Color(0.035f, 0.055f, 0.095f);
        private static float Scale => Mathf.Clamp(Screen.height / 950f, 0.8f, 2.5f);
        private static Vector2 Midpoint => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        private float Overview => Mathf.Min((Screen.width - 20f) / atlas.ImgW, (Screen.height - 144f * Scale) / atlas.ImgH);

        private void LocateHero(HeroController hero)
        {
            var room = atlas.Rooms.Find(candidate => string.Equals(candidate.RawScene, sourceScene, System.StringComparison.OrdinalIgnoreCase));
            hasPlayer = room != null;
            if (!hasPlayer) { ShowAll(); return; }
            var position = ((Component)hero).transform.position;
            player = new Vector2(room.Rx - atlas.Ox + position.x - room.OriginX,
                atlas.ImgH - room.Ry + atlas.Oy - position.y + room.OriginY);
            center = player;
            zoom = 2.6f * Scale;
            valid = false;
        }

        private void ShowAll()
        {
            center = new Vector2(atlas.ImgW / 2f, atlas.ImgH / 2f);
            zoom = Overview;
            valid = false;
        }

        private static Vector2 MouseOnScreen()
        {
            Vector3 mouse = Input.mousePosition;
            return new Vector2(mouse.x, Screen.height - mouse.y);
        }

        private static bool InsideMap(Vector2 position)
        {
            return position.x >= 0 && position.x < Screen.width && position.y >= 62 * Scale && position.y < Screen.height - 62 * Scale;
        }

        private void HandleMap()
        {
            Vector2 mouse = MouseOnScreen();
            Vector2 delta = mouse - previousMouse;
            previousMouse = mouse;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (panButton >= 0 && !Input.GetMouseButton(panButton)) panButton = -1;
            if (panButton >= 0) center -= delta / zoom;
            else if (InsideMap(mouse))
            {
                if (Input.GetMouseButtonDown(2)) panButton = 2;
                else if (shift && Input.GetMouseButtonDown(0)) panButton = 0;
            }
            if (delta.sqrMagnitude > 0 || Input.GetMouseButton(0) || panButton >= 0) keyboardAim = false;
            if (!keyboardAim) pointer = mouse;
            if (Input.GetKeyDown(KeyCode.Tab)) ShowAll();
            if (Input.GetKeyDown(KeyCode.Space))
            {
                LocateHero(HeroController.instance);
                pointer = Midpoint;
                keyboardAim = true;
            }
            if (panButton < 0) MoveCrosshair();
            bool inside = InsideMap(pointer);
            if (inside && panButton < 0 && Input.mouseScrollDelta.y != 0f)
            {
                float next = Mathf.Clamp(zoom * Mathf.Pow(1.3f, Input.mouseScrollDelta.y), Overview, 24f * Scale);
                center += (pointer - Midpoint) * (1f / zoom - 1f / next);
                zoom = next;
            }
            center.x = Mathf.Clamp(center.x, 0, atlas.ImgW);
            center.y = Mathf.Clamp(center.y, 0, atlas.ImgH);
            Vector2 world = center + (pointer - Midpoint) / zoom;
            valid = inside && atlas.TryPick(world.x, world.y, sourceScene, out hovered);
            if (!inside || panButton >= 0 || (!Input.GetMouseButtonDown(1) && !Input.GetKeyDown(KeyCode.T))) return;
            if (!valid) { Notify("这里无法落脚，请放大后选择房间内的空地"); return; }
            Close();
            StartCoroutine(Warp(hovered));
        }

        private void MoveCrosshair()
        {
            Vector2 direction = Vector2.zero;
            if (Input.GetKey(KeyCode.LeftArrow)) direction.x--;
            if (Input.GetKey(KeyCode.RightArrow)) direction.x++;
            if (Input.GetKey(KeyCode.UpArrow)) direction.y--;
            if (Input.GetKey(KeyCode.DownArrow)) direction.y++;
            if (direction == Vector2.zero) return;
            if (!InsideMap(pointer)) pointer = Midpoint;
            keyboardAim = true;
            Vector2 next = pointer + direction.normalized * (220f * Scale * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            pointer.x = Mathf.Clamp(next.x, 12 * Scale, Screen.width - 12 * Scale);
            pointer.y = Mathf.Clamp(next.y, 74 * Scale, Screen.height - 74 * Scale);
            center += (next - pointer) / zoom;
        }

        private Vector2 OnMap(float mapX, float mapY) => Midpoint + (new Vector2(mapX, mapY) - center) * zoom;

        private static void Fill(Rect area, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void Caption(Vector2 position, string text, Color color, float size, float width)
        {
            var bounds = new Rect(position.x - width / 2, position.y - size * Scale, width, 2 * size * Scale);
            label.fontSize = Mathf.RoundToInt(size * Scale);
            label.normal.textColor = Color.black;
            GUI.Label(new Rect(bounds.x + 1, bounds.y + 1, bounds.width, bounds.height), text, label);
            label.normal.textColor = color;
            GUI.Label(bounds, text, label);
        }

        private static void Mark(Vector2 position, Color color)
        {
            float radius = 10 * Scale;
            Fill(new Rect(position.x - radius, position.y - 1, radius * 2, 2), color);
            Fill(new Rect(position.x - 1, position.y - radius, 2, radius * 2), color);
            Fill(new Rect(position.x - 3, position.y - 3, 6, 6), color);
        }

        private void OnGUI()
        {
            bool showNotice = noticeUntil > Time.realtimeSinceStartup;
            if ((!visible && !showNotice) || Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            Color color = GUI.color;
            try
            {
                GUI.depth = -1000;
                GUI.color = Color.white;
                if (label == null)
                {
                    chinese = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
                    label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = chinese };
                }
                if (visible) DrawMap();
                if (showNotice)
                {
                    float width = Mathf.Min(Screen.width, 570 * Scale);
                    Fill(new Rect(Midpoint.x - width / 2, 72 * Scale, width, 44 * Scale), Ink);
                    Caption(new Vector2(Midpoint.x, 94 * Scale), notice, Gold, 17, width);
                }
            }
            catch (System.Exception error)
            {
                Close();
                noticeUntil = 0;
                Logger.LogError(error);
            }
            finally { GUI.depth = depth; GUI.color = color; }
        }

        private void DrawMap()
        {
            var viewport = new Rect(0, 0, Screen.width, Screen.height);
            Fill(viewport, Ink);
            for (int index = 0; index < atlas.Tiles.Count; index++)
            {
                var tile = atlas.Tiles[index];
                var rect = new Rect(OnMap(tile.X, tile.Y), new Vector2(tile.W * zoom, tile.H * zoom));
                if (rect.Overlaps(viewport)) GUI.DrawTexture(rect, textures[index]);
            }
            if (zoom < 4 * Scale)
            {
                foreach (var zone in atlas.Zones)
                {
                    var anchor = OnMap(zone.Mx, zone.My);
                    if (viewport.Contains(anchor) && (anchor - pointer).sqrMagnitude > 3600 * Scale * Scale)
                        Caption(anchor, zone.Zh, Color.white, zoom < 0.6f * Scale ? 12 : 16, 260 * Scale);
                }
                foreach (var panel in atlas.Panels)
                    Caption(OnMap(panel.X + panel.W / 2f, panel.Y), panel.Zh, Gold, 14, 280 * Scale);
            }
            if (hasPlayer)
            {
                var marker = OnMap(player.x, player.y);
                Fill(new Rect(marker.x - 4 * Scale, marker.y - 4 * Scale, 8 * Scale, 8 * Scale), Cyan);
                Caption(marker + Vector2.up * 24 * Scale, "当前位置", Cyan, 14, 140 * Scale);
            }
            if (InsideMap(pointer) && panButton < 0)
                Mark(valid ? OnMap(hovered.MapX, hovered.MapY) : pointer, valid ? Gold : new Color(1f, 0.48f, 0.42f));
            float bar = 62 * Scale;
            Fill(new Rect(0, 0, Screen.width, bar), Ink);
            Fill(new Rect(0, Screen.height - bar, Screen.width, bar), Ink);
            string target = panButton >= 0 ? "移动地图" : valid ? $"{hovered.Room.Zh}   ·   {hovered.Room.RawScene}   ({hovered.WorldX:F1}, {hovered.WorldY:F1})    右键传送" : "自由传送    移到房间内的空地，十字变金色即可传送";
            Caption(new Vector2(Midpoint.x, bar / 2), target, valid ? Gold : Color.white, 19, Screen.width);
            Caption(new Vector2(Midpoint.x, Screen.height - bar / 2), "左键拖十字  方向键微调  中键 / Shift+左键拖图  滚轮缩放  右键 / T 传送  Tab 全图  空格定位  F8 关闭", Color.white, 16, Screen.width);
        }
    }
}
