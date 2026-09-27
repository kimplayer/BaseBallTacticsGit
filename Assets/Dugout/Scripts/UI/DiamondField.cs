using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dugout
{
    /// <summary>Presentation-only projection of a combatant; the field never changes battle state.</summary>
    public sealed class FieldToken
    {
        public string id, name, role, badge;
        public int hp, maxHp, slot, number;
        public bool enemy, selected;
    }

    /// <summary>A resolution-independent, painted stadium with accessible formation buttons.</summary>
    public sealed class DiamondField : VisualElement
    {
        static readonly Color Navy = Hex("0b151b");
        static readonly Color Teal = Hex("54d6bb");
        static readonly Color Coral = Hex("ee8c7c");
        static readonly Color Cream = Hex("eef2e8");
        static readonly Color Gold = Hex("cfb879");
        readonly List<FieldToken> own = new List<FieldToken>();
        readonly List<FieldToken> away = new List<FieldToken>();
        readonly List<SlotView> views = new List<SlotView>();
        readonly HashSet<int> ownTargets = new HashSet<int>();
        readonly HashSet<int> awayTargets = new HashSet<int>();
        string selectedId;
        bool tactical;

        public Action<bool, int> SlotClicked;

        public bool Tactical
        {
            get => tactical;
            set
            {
                if (tactical == value) return;
                tactical = value;
                RebuildTokens();
                MarkDirtyRepaint();
            }
        }

        public DiamondField()
        {
            name = "diamond-field";
            style.flexGrow = 1;
            style.minHeight = 240;
            style.overflow = Overflow.Hidden;
            style.backgroundColor = Navy;
            generateVisualContent += DrawField;
            RegisterCallback<GeometryChangedEvent>(_ => PositionTokens());
            pickingMode = PickingMode.Position;
        }

        public void SetPlayers(List<FieldToken> friendly, List<FieldToken> enemies)
        {
            own.Clear();
            away.Clear();
            if (friendly != null) own.AddRange(friendly);
            if (enemies != null) away.AddRange(enemies);
            RebuildTokens();
        }

        public void SetSelected(string id)
        {
            selectedId = id;
            foreach (var view in views) StyleSlot(view);
            MarkDirtyRepaint();
        }

        public void SetTargetSlots(IEnumerable<int> friendly, IEnumerable<int> enemy)
        {
            ownTargets.Clear();
            awayTargets.Clear();
            if (friendly != null) foreach (var slot in friendly) ownTargets.Add(slot);
            if (enemy != null) foreach (var slot in enemy) awayTargets.Add(slot);
            foreach (var view in views) StyleSlot(view);
            MarkDirtyRepaint();
        }

        void RebuildTokens()
        {
            Clear();
            views.Clear();
            if (!tactical) return;
            for (int side = 0; side < 2; side++)
            {
                bool enemy = side == 1;
                var roster = enemy ? away : own;
                for (int slot = 0; slot < 6; slot++)
                {
                    int index = slot;
                    FieldToken token = roster.Find(p => p != null && p.slot == index);
                    var view = new SlotView { enemy = enemy, slot = index, token = token };
                    var button = new Button(() => SlotClicked?.Invoke(enemy, index));
                    view.button = button;
                    button.name = (enemy ? "enemy-slot-" : "friendly-slot-") + index;
                    button.style.position = Position.Absolute;
                    button.style.marginLeft = button.style.marginRight = 0;
                    button.style.marginTop = button.style.marginBottom = 0;
                    button.style.paddingLeft = button.style.paddingRight = 8;
                    button.style.paddingTop = button.style.paddingBottom = 5;
                    button.style.borderTopLeftRadius = button.style.borderTopRightRadius = 8;
                    button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius = 8;
                    button.style.justifyContent = Justify.SpaceBetween;
                    button.style.flexDirection = FlexDirection.Column;
                    button.tooltip = token == null
                        ? (enemy ? "상대 " : "우리 팀 ") + (slot < 3 ? "전열 " : "후열 ") + (slot % 3 + 1)
                        : token.name + " · " + token.role + " · HP " + token.hp + "/" + token.maxHp;
                    if (token == null)
                    {
                        var plus = Text("+", 24, Alpha(enemy ? Coral : Teal, .48f));
                        plus.style.flexGrow = 1;
                        plus.style.unityTextAlign = TextAnchor.MiddleCenter;
                        button.Add(plus);
                        var empty = Text(slot < 3 ? "전열" : "후열", 10, Hex("60767b"));
                        empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                        button.Add(empty);
                    }
                    else
                    {
                        var header = new VisualElement();
                        header.pickingMode = PickingMode.Ignore;
                        header.style.flexDirection = FlexDirection.Row;
                        header.style.alignItems = Align.Center;
                        header.style.justifyContent = Justify.SpaceBetween;
                        var role = Text(string.IsNullOrEmpty(token.role) ? "선수" : token.role, 9, enemy ? Coral : Teal);
                        role.style.unityFontStyleAndWeight = FontStyle.Bold;
                        header.Add(role);
                        header.Add(Text(token.number.ToString("00"), 11, Hex("82959a")));
                        button.Add(header);

                        var body = new VisualElement();
                        body.pickingMode = PickingMode.Ignore;
                        body.style.flexDirection = FlexDirection.Row;
                        body.style.alignItems = Align.Center;
                        body.style.flexGrow = 1;
                        var portrait = new CapPortrait(enemy, token.number);
                        portrait.style.width = 32;
                        portrait.style.height = 32;
                        portrait.style.flexShrink = 0;
                        portrait.style.marginRight = 5;
                        body.Add(portrait);
                        var playerName = Text(token.name ?? "선수", 13, Cream);
                        playerName.style.unityFontStyleAndWeight = FontStyle.Bold;
                        playerName.style.flexGrow = 1;
                        playerName.style.whiteSpace = WhiteSpace.NoWrap;
                        playerName.style.overflow = Overflow.Hidden;
                        body.Add(playerName);
                        button.Add(body);

                        var bar = new VisualElement();
                        bar.pickingMode = PickingMode.Ignore;
                        bar.style.height = 3;
                        bar.style.backgroundColor = Hex("2c4047");
                        bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius = 3;
                        bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 3;
                        var fill = new VisualElement();
                        fill.pickingMode = PickingMode.Ignore;
                        fill.style.height = 3;
                        fill.style.width = Length.Percent(token.maxHp > 0 ? Mathf.Clamp01((float)token.hp / token.maxHp) * 100 : 0);
                        fill.style.backgroundColor = token.hp <= token.maxHp * .3f ? Coral : (enemy ? Coral : Teal);
                        bar.Add(fill);
                        button.Add(bar);

                        var footer = new VisualElement();
                        footer.pickingMode = PickingMode.Ignore;
                        footer.style.flexDirection = FlexDirection.Row;
                        footer.style.justifyContent = Justify.SpaceBetween;
                        footer.style.marginTop = 3;
                        footer.Add(Text(Mathf.Max(0, token.hp) + " / " + token.maxHp, 9, Hex("9fb1b1")));
                        if (!string.IsNullOrEmpty(token.badge))
                        {
                            var badge = Text(token.badge, 9, Gold);
                            badge.style.maxWidth = 55;
                            badge.style.overflow = Overflow.Hidden;
                            badge.style.whiteSpace = WhiteSpace.NoWrap;
                            footer.Add(badge);
                        }
                        button.Add(footer);
                    }
                    button.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        button.style.backgroundColor = enemy ? Hex("392c30") : Hex("1b3b3d");
                    });
                    button.RegisterCallback<PointerLeaveEvent>(_ => StyleSlot(view));
                    Add(button);
                    views.Add(view);
                    StyleSlot(view);
                }
            }
            PositionTokens();
        }

        void StyleSlot(SlotView view)
        {
            bool target = (view.enemy ? awayTargets : ownTargets).Contains(view.slot);
            bool selected = view.token != null && (view.token.id == selectedId || (selectedId == null && view.token.selected));
            Color accent = view.enemy ? Coral : Teal;
            Color border = selected ? Gold : target ? accent : view.token == null ? Alpha(accent, .17f) : Alpha(accent, .54f);
            var s = view.button.style;
            s.borderTopColor = s.borderRightColor = s.borderBottomColor = s.borderLeftColor = border;
            s.borderTopWidth = s.borderRightWidth = s.borderBottomWidth = s.borderLeftWidth = selected || target ? 2 : 1;
            s.backgroundColor = selected ? Hex("293930") : target ? (view.enemy ? Hex("372a2b") : Hex("174137")) : view.token == null ? new Color(.04f, .11f, .12f, .58f) : Hex("10242b");
            s.opacity = view.token != null && view.token.hp <= 0 ? .38f : 1f;
        }

        void PositionTokens()
        {
            float width = contentRect.width;
            float height = contentRect.height;
            if (width <= 0 || height <= 0) return;
            float cardWidth = Mathf.Clamp(width * .127f, 72, 122);
            float cardHeight = Mathf.Clamp(height * .208f, 72, 94);
            foreach (var view in views)
            {
                Vector2 point = SlotPosition(view.enemy, view.slot);
                view.button.style.left = point.x * width - cardWidth * .5f;
                view.button.style.top = point.y * height - cardHeight * .5f;
                view.button.style.width = cardWidth;
                view.button.style.height = cardHeight;
            }
        }

        static Vector2 SlotPosition(bool enemy, int slot)
        {
            int col = slot % 3;
            bool rear = slot >= 3;
            return enemy ? new Vector2(.585f + .15f * col, rear ? .185f : .425f)
                         : new Vector2(.115f + .15f * col, rear ? .815f : .575f);
        }

        void DrawField(MeshGenerationContext context)
        {
            float width = contentRect.width;
            float height = contentRect.height;
            if (width <= 0 || height <= 0) return;
            var d = new FieldPainter(context.painter2D, width, height);
            d.Rect(0, 0, 1, 1, Navy);

            // A fine plan-paper grid keeps the scene technical without competing with units.
            for (int i = 1; i < 28; i++) d.Line(i / 28f, 0, i / 28f, 1, Alpha(Teal, .033f));
            for (int i = 1; i < 17; i++) d.Line(0, i / 17f, 1, i / 17f, Alpha(Teal, .033f));

            d.Polygon(new[] { new Vector2(.035f, .13f), new Vector2(.27f, .43f), new Vector2(.36f, .17f) }, Alpha(Teal, .025f));
            d.Polygon(new[] { new Vector2(.965f, .13f), new Vector2(.73f, .43f), new Vector2(.64f, .17f) }, Alpha(Teal, .025f));

            // Stands and the warning track are complete rings built from the same field contour.
            d.Stadium(.505f, .505f, .448f, .46f, Hex("13252b"));
            for (int row = 0; row < 5; row++)
                d.StadiumStroke(.505f, .505f, .442f - row * .006f, .450f - row * .007f, Hex("284046"), .7f);
            d.Stadium(.505f, .505f, .397f, .413f, Hex("385146"));
            d.Stadium(.505f, .505f, .388f, .402f, Hex("173b34"));
            d.StadiumStroke(.505f, .505f, .39f, .404f, Alpha(Gold, .58f), 1.2f);

            // Concentric mowing bands follow the outfield's fan, clipped geometrically at the foul lines.
            for (int stripe = 0; stripe < 9; stripe++)
            {
                float radius = .36f - stripe * .029f;
                d.FanBand(.505f, .811f, radius * 1.01f, radius * 1.80f, .017f,
                    stripe % 2 == 0 ? Alpha(Teal, .065f) : Alpha(Navy, .055f));
            }

            // Infield, grass cutout and dirt circles. Perspective is intentionally shallow.
            var home = new Vector2(.505f, .805f);
            var first = new Vector2(.675f, .602f);
            var second = new Vector2(.505f, .399f);
            var third = new Vector2(.335f, .602f);
            d.Polygon(new[] { new Vector2(.505f, .848f), new Vector2(.711f, .602f), new Vector2(.505f, .356f), new Vector2(.299f, .602f) }, Hex("695f49"));
            d.Polygon(new[] { home, first, second, third }, Hex("8c7a56"));
            d.Polygon(new[] { new Vector2(.505f, .744f), new Vector2(.625f, .602f), new Vector2(.505f, .459f), new Vector2(.385f, .602f) }, Hex("234d3d"));
            d.PolygonOutline(new[] { home, first, second, third }, Alpha(Cream, .38f), 1.2f);
            d.Ellipse(.505f, .602f, .025f, .033f, Hex("9e8860"));
            d.Rect(.493f, .600f, .024f, .004f, Cream);
            d.Ellipse(home.x, home.y, .038f, .05f, Hex("8c7a56"));
            d.Line(home.x, home.y, .199f, .44f, Alpha(Cream, .68f), 1.3f);
            d.Line(home.x, home.y, .811f, .44f, Alpha(Cream, .68f), 1.3f);
            d.Line(home.x, home.y, .505f, .40f, Alpha(Cream, .12f), .8f);
            d.Base(first, .0065f, .010f, Cream);
            d.Base(second, .0065f, .010f, Cream);
            d.Base(third, .0065f, .010f, Cream);
            d.Polygon(new[] { new Vector2(.499f, .8f), new Vector2(.511f, .8f), new Vector2(.511f, .810f), new Vector2(.505f, .816f), new Vector2(.499f, .810f) }, Cream);
            d.RectOutline(.477f, .786f, .018f, .037f, Alpha(Cream, .60f), 1);
            d.RectOutline(.515f, .786f, .018f, .037f, Alpha(Cream, .60f), 1);

            // Dugout roofs and stadium furniture sit outside the chalk lines.
            d.Polygon(new[] { new Vector2(.231f, .705f), new Vector2(.249f, .682f), new Vector2(.355f, .81f), new Vector2(.336f, .833f) }, Hex("1c3338"));
            d.Line(.24f, .707f, .34f, .827f, Alpha(Teal, .35f), 2);
            d.Polygon(new[] { new Vector2(.779f, .705f), new Vector2(.761f, .682f), new Vector2(.655f, .81f), new Vector2(.674f, .833f) }, Hex("1c3338"));
            d.Line(.770f, .707f, .67f, .827f, Alpha(Teal, .35f), 2);
            DrawFloodlight(d, .078f, .236f);
            DrawFloodlight(d, .932f, .236f);
            d.Rect(.426f, .042f, .16f, .037f, Hex("29413f"));
            for (int lamp = 0; lamp < 14; lamp++) d.Rect(.436f + lamp * .010f, .052f, .006f, .015f, Alpha(Gold, lamp % 3 == 0 ? .66f : .24f));

            if (tactical)
            {
                // Shade the pitch so the functional battle pieces have strong contrast.
                d.Rect(0, 0, 1, 1, new Color(.025f, .06f, .08f, .30f));
                d.Dashed(.487f, .16f, .523f, .84f, Alpha(Gold, .23f));
                for (int arrow = 0; arrow < 3; arrow++)
                {
                    float py = .44f + arrow * .061f;
                    d.Polyline(new[] { new Vector2(.479f, py), new Vector2(.49f, py + .015f), new Vector2(.479f, py + .03f) }, Alpha(Teal, .45f), 1.4f);
                    d.Polyline(new[] { new Vector2(.532f, py), new Vector2(.521f, py + .015f), new Vector2(.532f, py + .03f) }, Alpha(Coral, .45f), 1.4f);
                }
                foreach (var view in views)
                {
                    if (!(view.enemy ? awayTargets : ownTargets).Contains(view.slot)) continue;
                    var point = SlotPosition(view.enemy, view.slot);
                    d.EllipseOutline(point.x, point.y, .072f, .115f, Alpha(view.enemy ? Coral : Teal, .26f), 1.5f);
                }
            }
            else
            {
                DrawPlayer(d, .505f, .589f, false);
                DrawPlayer(d, .505f, .841f, false);
                DrawPlayer(d, .670f, .570f, false);
                DrawPlayer(d, .605f, .440f, false);
                DrawPlayer(d, .389f, .440f, false);
                DrawPlayer(d, .336f, .570f, false);
                DrawPlayer(d, .288f, .318f, false);
                DrawPlayer(d, .505f, .230f, false);
                DrawPlayer(d, .720f, .318f, false);
                d.Dashed(.508f, .579f, .508f, .77f, Alpha(Gold, .6f));
                d.EllipseOutline(.505f, .589f, .027f, .043f, Alpha(Teal, .4f), 1);
                d.EllipseOutline(.505f, .589f, .035f, .055f, Alpha(Teal, .15f), 1);
            }

            // Tiny survey marks frame the illustration like an architect's field plan.
            foreach (float x in new[] { .022f, .978f })
                foreach (float y in new[] { .041f, .959f })
                {
                    d.Line(x - .006f, y, x + .006f, y, Alpha(Cream, .3f));
                    d.Line(x, y - .01f, x, y + .01f, Alpha(Cream, .3f));
                }
        }

        static void DrawFloodlight(FieldPainter d, float x, float y)
        {
            d.Line(x, y, x, y + .15f, Hex("2c464c"), 2);
            d.Rect(x - .018f, y - .009f, .036f, .038f, Hex("31474b"));
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                    d.Rect(x - .014f + col * .008f, y - .003f + row * .015f, .005f, .008f, Alpha(Cream, .60f));
        }

        static void DrawPlayer(FieldPainter d, float x, float y, bool enemy)
        {
            d.Ellipse(x + .003f, y + .021f, .013f, .009f, new Color(0, 0, 0, .22f));
            d.Line(x - .003f, y + .009f, x - .004f, y + .022f, Hex("abc7b6"), 2.5f);
            d.Line(x + .003f, y + .009f, x + .004f, y + .022f, Hex("abc7b6"), 2.5f);
            d.Polygon(new[] { new Vector2(x - .006f, y - .002f), new Vector2(x + .006f, y - .002f), new Vector2(x + .007f, y + .013f), new Vector2(x - .007f, y + .013f) }, Cream);
            d.Ellipse(x, y - .006f, .007f, .011f, Hex("d2b99a"));
            d.Ellipse(x, y - .010f, .008f, .009f, enemy ? Coral : Teal);
            d.Line(x, y - .003f, x + .009f, y - .003f, enemy ? Coral : Teal, 2);
        }

        static Label Text(string value, int size, Color color)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            label.style.marginLeft = label.style.marginRight = 0;
            label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = 0;
            label.style.paddingTop = label.style.paddingBottom = 0;
            return label;
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }

        static Color Alpha(Color color, float alpha) { color.a = alpha; return color; }

        sealed class SlotView
        {
            public bool enemy;
            public int slot;
            public FieldToken token;
            public Button button;
        }

        sealed class CapPortrait : VisualElement
        {
            public CapPortrait(bool enemy, int number)
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += context =>
                {
                    var d = new FieldPainter(context.painter2D, contentRect.width, contentRect.height);
                    Color team = enemy ? Coral : Teal;
                    d.Ellipse(.5f, .53f, .47f, .47f, Alpha(team, .10f));
                    d.Polygon(new[] { new Vector2(.13f, 1f), new Vector2(.19f, .8f), new Vector2(.36f, .70f), new Vector2(.64f, .70f), new Vector2(.82f, .8f), new Vector2(.87f, 1f) }, Hex("dce4d9"));
                    d.Polygon(new[] { new Vector2(.38f, .70f), new Vector2(.5f, .84f), new Vector2(.62f, .70f) }, Hex("253b3d"));
                    d.Ellipse(.5f, .47f, .215f, .27f, Hex("d8b99a"));
                    d.Ellipse(.5f, .30f, .26f, .20f, team);
                    d.Rect(.25f, .29f, .52f, .13f, team);
                    d.Rect(.24f, .38f, .61f, .07f, enemy ? Hex("a95851") : Hex("298a7c"));
                    d.Rect(.485f, .17f, .036f, .11f, Cream);
                    d.Line(.5f, .85f, .5f, .99f, Hex("99a69e"), .8f);
                };
            }
        }

        /// <summary>Small normalized-coordinate vector vocabulary. No external art or textures.</summary>
        sealed class FieldPainter
        {
            readonly Painter2D pen;
            readonly float w, h;
            public FieldPainter(Painter2D pen, float width, float height) { this.pen = pen; w = width; h = height; }
            Vector2 P(float x, float y) => new Vector2(x * w, y * h);
            Vector2 P(Vector2 point) => P(point.x, point.y);

            public void Polygon(Vector2[] points, Color color)
            {
                if (points.Length < 3) return;
                pen.fillColor = color;
                pen.BeginPath();
                pen.MoveTo(P(points[0]));
                for (int i = 1; i < points.Length; i++) pen.LineTo(P(points[i]));
                pen.ClosePath();
                pen.Fill();
            }
            public void PolygonOutline(Vector2[] points, Color color, float thickness)
            {
                pen.strokeColor = color;
                pen.lineWidth = thickness;
                pen.BeginPath();
                pen.MoveTo(P(points[0]));
                for (int i = 1; i < points.Length; i++) pen.LineTo(P(points[i]));
                pen.ClosePath();
                pen.Stroke();
            }
            public void Polyline(Vector2[] points, Color color, float thickness)
            {
                pen.strokeColor = color;
                pen.lineWidth = thickness;
                pen.BeginPath();
                pen.MoveTo(P(points[0]));
                for (int i = 1; i < points.Length; i++) pen.LineTo(P(points[i]));
                pen.Stroke();
            }
            public void Line(float x1, float y1, float x2, float y2, Color color, float thickness = 1)
            {
                pen.strokeColor = color;
                pen.lineWidth = thickness;
                pen.BeginPath();
                pen.MoveTo(P(x1, y1));
                pen.LineTo(P(x2, y2));
                pen.Stroke();
            }
            public void Dashed(float x1, float y1, float x2, float y2, Color color)
            {
                for (int i = 0; i < 18; i++)
                {
                    float from = i / 18f, to = (i + .45f) / 18f;
                    Line(Mathf.Lerp(x1, x2, from), Mathf.Lerp(y1, y2, from), Mathf.Lerp(x1, x2, to), Mathf.Lerp(y1, y2, to), color);
                }
            }
            public void Rect(float x, float y, float width, float height, Color color)
            {
                Polygon(new[] { new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height), new Vector2(x, y + height) }, color);
            }
            public void RectOutline(float x, float y, float width, float height, Color color, float thickness)
            {
                PolygonOutline(new[] { new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height), new Vector2(x, y + height) }, color, thickness);
            }
            public void Base(Vector2 center, float rx, float ry, Color color)
            {
                Polygon(new[] { new Vector2(center.x, center.y - ry), new Vector2(center.x + rx, center.y), new Vector2(center.x, center.y + ry), new Vector2(center.x - rx, center.y) }, color);
            }
            Vector2[] Oval(float x, float y, float rx, float ry)
            {
                var points = new Vector2[40];
                for (int i = 0; i < points.Length; i++)
                {
                    float angle = 2 * Mathf.PI * i / points.Length;
                    points[i] = new Vector2(x + Mathf.Cos(angle) * rx, y + Mathf.Sin(angle) * ry);
                }
                return points;
            }
            public void Ellipse(float x, float y, float rx, float ry, Color color) => Polygon(Oval(x, y, rx, ry), color);
            public void EllipseOutline(float x, float y, float rx, float ry, Color color, float width) => PolygonOutline(Oval(x, y, rx, ry), color, width);
            Vector2[] StadiumContour(float cx, float cy, float rx, float ry)
            {
                var points = new Vector2[43];
                for (int i = 0; i <= 40; i++)
                {
                    float angle = Mathf.Lerp(180f, 360f, i / 40f) * Mathf.Deg2Rad;
                    points[i] = new Vector2(cx + Mathf.Cos(angle) * rx, cy + Mathf.Sin(angle) * ry);
                }
                points[41] = new Vector2(cx + rx * .10f, cy + ry * .92f);
                points[42] = new Vector2(cx - rx * .10f, cy + ry * .92f);
                return points;
            }
            public void Stadium(float cx, float cy, float rx, float ry, Color color) => Polygon(StadiumContour(cx, cy, rx, ry), color);
            public void StadiumStroke(float cx, float cy, float rx, float ry, Color color, float thickness) => PolygonOutline(StadiumContour(cx, cy, rx, ry), color, thickness);
            public void FanBand(float cx, float cy, float rx, float ry, float thickness, Color color)
            {
                var points = new Vector2[50];
                for (int i = 0; i < 25; i++)
                {
                    float angle = Mathf.Lerp(218f, 322f, i / 24f) * Mathf.Deg2Rad;
                    points[i] = new Vector2(cx + Mathf.Cos(angle) * rx, cy + Mathf.Sin(angle) * ry);
                    float back = Mathf.Lerp(322f, 218f, i / 24f) * Mathf.Deg2Rad;
                    points[25 + i] = new Vector2(cx + Mathf.Cos(back) * (rx - thickness), cy + Mathf.Sin(back) * (ry - thickness * 1.8f));
                }
                Polygon(points, color);
            }
        }
    }
}
