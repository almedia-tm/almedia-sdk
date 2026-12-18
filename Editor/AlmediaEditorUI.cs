using UnityEditor;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    /// <summary>
    /// What the SDK's editor windows share: a header band, section headers, the logo and diff rows,
    /// around the editor's own controls. Colors follow the editor skin.
    /// </summary>
    internal static class AlmediaEditorUI
    {
        internal enum Row { Plain, Removed, Added, Flagged }

        internal const float GutterWidth = 44, SignWidth = 20;

        // Under the window's content, which the section headers span.
        private const int BodyPadding = 14;

        private const string ImageFolder = "Packages/com.almedia.sdk/Editor/Images/";

        internal sealed class Palette
        {
            public readonly Color Band, BandLine, Divider, Header, HeaderLine,
                Code, CodeLine, Gutter, GutterLine, GutterText, GutterHover, Fold, FoldLine, FoldText,
                RemovedRow, AddedRow, FlaggedRow, RemovedSign, AddedSign, FlaggedSign, RemovedCode, AddedCode, PlainCode,
                Text, Strong, Muted, Faint;

            public Palette(bool dark)
            {
                Color C(string d, string l) => Hex(dark ? d : l);

                Band = C("#333333", "#d4d4d4"); BandLine = C("#222222", "#a8a8a8"); Divider = C("#282828", "#bcbcbc");
                // The editor's own foldout headers, as in its render pipeline inspectors.
                Header = dark ? new Color(0.1f, 0.1f, 0.1f, 0.2f) : new Color(1f, 1f, 1f, 0.2f);
                HeaderLine = dark ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.6f, 0.6f, 0.6f);
                Code = C("#232323", "#f4f4f4"); CodeLine = C("#1a1a1a", "#a8a8a8");
                Gutter = C("#1d1d1d", "#e6e6e6"); GutterLine = C("#2a2a2a", "#cacaca");
                GutterText = C("#6c99c4", "#3b6ea5"); GutterHover = C("#8ec5fa", "#1f63b5");
                Fold = C("#1b1b1b", "#e0e0e0"); FoldLine = C("#292929", "#cacaca"); FoldText = C("#666666", "#8a8a8a");
                RemovedRow = C("#dc444421", "#dc44442e"); AddedRow = C("#44c06621", "#2ea0502e"); FlaggedRow = C("#ffffff05", "#00000008");
                RemovedSign = C("#e06c75", "#c0392b"); AddedSign = C("#6cc685", "#22863a"); FlaggedSign = C("#e2a03f", "#b57614");
                RemovedCode = C("#e5a5a5", "#8b1d22"); AddedCode = C("#a6e3b7", "#165c2b"); PlainCode = C("#dcdcdc", "#1f1f1f");
                Text = C("#dcdcdc", "#1e1e1e"); Strong = C("#ececec", "#0d0d0d"); Muted = C("#b4b4b4", "#474747"); Faint = C("#8d8d8d", "#6b6b6b");
            }
        }

        internal sealed class Styles
        {
            public readonly GUIStyle Title, Text, Strong, Muted, Centered, HeaderTitle, Path, Gutter, FoldText, SubHeading,
                Band, Body, Indent, CodeBox;

            public readonly GUIStyle[] CodeText = new GUIStyle[4], SignText = new GUIStyle[4];

            public Styles(Palette p)
            {
                var mono = EditorGUIUtility.Load("Fonts/RobotoMono/RobotoMono-Regular.ttf") as Font;

                Title = Inline(p.Strong, 16, FontStyle.Bold);
                Text = Wrapped(p.Text, 12);
                Strong = Wrapped(p.Strong, 12, FontStyle.Bold);
                Muted = Wrapped(p.Muted, 12);
                Centered = Wrapped(p.Faint, 12);
                Centered.alignment = TextAnchor.UpperCenter;
                HeaderTitle = Inline(p.Strong, 12, FontStyle.Bold);
                Path = Inline(p.Text, 12);
                Path.clipping = TextClipping.Clip;
                SubHeading = Wrapped(p.Strong, 11, FontStyle.Bold);
                SubHeading.margin = new RectOffset(0, 0, 8, 4);

                Color[] code = { p.PlainCode, p.RemovedCode, p.AddedCode, p.PlainCode };
                Color[] sign = { p.Faint, p.RemovedSign, p.AddedSign, p.FlaggedSign };
                for (int i = 0; i < 4; i++)
                {
                    // The same top as the line number, so that both sit centered in the row.
                    CodeText[i] = Wrapped(code[i], 11, font: mono);
                    CodeText[i].margin = new RectOffset();
                    CodeText[i].padding = new RectOffset(4, 10, 2, 4);
                    SignText[i] = Inline(sign[i], 11, FontStyle.Bold, mono);
                    SignText[i].alignment = TextAnchor.UpperCenter;
                    SignText[i].padding = new RectOffset(0, 0, 2, 2);
                }
                Gutter = Inline(p.GutterText, 11, font: mono);
                Gutter.alignment = TextAnchor.UpperRight;
                Gutter.padding = new RectOffset(0, 9, 2, 2);
                Gutter.hover.textColor = p.GutterHover;
                FoldText = Inline(p.FoldText, 10, font: mono);
                FoldText.padding = new RectOffset(12, 0, 0, 0);

                Band = Box(BodyPadding, BodyPadding, 12, 12);
                Body = Box(BodyPadding, BodyPadding, 0, 16);
                Indent = Box(16, 0, 4, 8);
                // Edges in line with the help boxes beside it.
                CodeBox = Box(1, 1, 1, 1);
                CodeBox.margin = new RectOffset(EditorStyles.helpBox.margin.left, EditorStyles.helpBox.margin.right, 0, 0);
            }

            private static GUIStyle Inline(Color color, int size, FontStyle fontStyle = FontStyle.Normal, Font font = null)
            {
                var style = new GUIStyle(EditorStyles.label)
                {
                    fontSize = size, fontStyle = fontStyle, wordWrap = false, richText = false,
                    alignment = TextAnchor.MiddleLeft, padding = new RectOffset(), margin = new RectOffset(),
                };
                if (font != null) style.font = font;
                SetColor(style, color);
                return style;
            }

            private static GUIStyle Wrapped(Color color, int size, FontStyle fontStyle = FontStyle.Normal, Font font = null)
            {
                var style = new GUIStyle(EditorStyles.label)
                {
                    fontSize = size, fontStyle = fontStyle, wordWrap = true, richText = false, stretchWidth = true,
                    margin = new RectOffset(0, 0, 2, 2), padding = new RectOffset(0, 0, 1, 2),
                };
                if (font != null) style.font = font;
                SetColor(style, color);
                return style;
            }

            private static GUIStyle Box(int left, int right, int top, int bottom)
                => new GUIStyle { padding = new RectOffset(left, right, top, bottom), margin = new RectOffset() };

            private static void SetColor(GUIStyle style, Color color)
            {
                foreach (var state in new[] { style.normal, style.hover, style.active, style.focused,
                             style.onNormal, style.onHover, style.onActive, style.onFocused })
                    state.textColor = color;
            }
        }

        private static Palette _dark, _light;
        private static Styles _styles;
        private static bool _stylesDark;

        internal static Palette Colors => EditorGUIUtility.isProSkin ? _dark ??= new Palette(true) : _light ??= new Palette(false);

        /// <summary>Only inside OnGUI: the styles copy the editor's own.</summary>
        internal static Styles Style
        {
            get
            {
                bool dark = EditorGUIUtility.isProSkin;
                if (_styles == null || _stylesDark != dark)
                {
                    _styles = new Styles(Colors);
                    _stylesDark = dark;
                }
                return _styles;
            }
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }

        #region Pointer

        // What a scroll view shows, in the coordinates of its content. IMGUI hands a scroll view's
        // content the clicks on whatever covers it, such as the band above it.
        private static readonly Rect Everywhere = new Rect(-1e6f, -1e6f, 2e6f, 2e6f);
        private static Rect _viewport = Everywhere;
        private static bool _hoverSeen;

        internal static void BeginGUI()
        {
            _hoverSeen = false;
            _viewport = Everywhere;
        }

        /// <summary>Repaints while the pointer is over something that lights up, and once when it leaves.</summary>
        internal static void EndGUI(EditorWindow window, EventType type, ref bool lit)
        {
            if ((type == EventType.MouseMove && (_hoverSeen || lit)) || type == EventType.MouseLeaveWindow) window.Repaint();
            if (type == EventType.Repaint) lit = _hoverSeen;
        }

        internal static Vector2 BeginScroll(Vector2 scroll, Rect view)
        {
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            _viewport = view.width > 0 ? new Rect(scroll, view.size) : Everywhere;
            return scroll;
        }

        internal static void EndScroll(ref Rect view)
        {
            EditorGUILayout.EndScrollView();
            _viewport = Everywhere;
            if (Event.current.type == EventType.Repaint) view = GUILayoutUtility.GetLastRect();
        }

        internal static bool Hover(Rect rect)
        {
            var mouse = Event.current.mousePosition;
            bool hover = GUI.enabled && rect.Contains(mouse) && _viewport.Contains(mouse);
            _hoverSeen |= hover;
            return hover;
        }

        // A click that IMGUI's own controls left alone. Using it keeps the rest of this pass from laying out again.
        private static bool Clicked(Rect rect)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !rect.Contains(e.mousePosition) || !_viewport.Contains(e.mousePosition))
                return false;
            // What it folds moves the control IDs below. A text field left in focus would hand its text to another.
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
            e.Use();
            return true;
        }

        #endregion

        #region Drawing

        private static bool Repainting => Event.current.type == EventType.Repaint;

        internal static void Fill(Rect rect, Color color)
        {
            if (Repainting && color.a > 0) EditorGUI.DrawRect(rect, color);
        }

        private static void Frame(Rect rect, Color fill, Color line, float radius)
        {
            if (!Repainting) return;
            GUI.DrawTexture(rect, EditorGUIUtility.whiteTexture, ScaleMode.StretchToFill, true, 0, fill, 0, radius);
            GUI.DrawTexture(rect, EditorGUIUtility.whiteTexture, ScaleMode.StretchToFill, true, 0, line, 1, radius);
        }

        private static void Arrow(Rect row, float x, bool open)
        {
            if (Repainting) EditorStyles.foldout.Draw(new Rect(x, row.center.y - 6.5f, 13, 13), false, false, open, false);
        }

        #endregion

        #region Layout

        /// <summary>The full-width band at the top of a window.</summary>
        internal static void BeginBand()
        {
            var rect = EditorGUILayout.BeginVertical(Style.Band);
            Fill(rect, Colors.Band);
            Fill(new Rect(rect.x, rect.yMax - 1, rect.width, 1), Colors.BandLine);
        }

        internal static void EndBand() => EditorGUILayout.EndVertical();

        internal static void Divider(float space = 10)
        {
            GUILayout.Space(space);
            Fill(GUILayoutUtility.GetRect(0, 1, GUILayout.ExpandWidth(true)), Colors.Divider);
            GUILayout.Space(space);
        }

        /// <summary>Content set in under a file row.</summary>
        internal static void BeginIndent() => EditorGUILayout.BeginVertical(Style.Indent);

        internal static void EndIndent() => EditorGUILayout.EndVertical();

        /// <summary>What a section is for, in plain text.</summary>
        internal static void Description(string text) => GUILayout.Label(text, Style.Muted);

        internal static void SubHeading(string text) => GUILayout.Label(text, Style.SubHeading);

        internal static void EmptyState(string text)
        {
            GUILayout.Space(28);
            GUILayout.Label(text, Style.Centered);
        }

        /// <summary>The Almedia logo, the given number of points high. False when its image is missing.</summary>
        internal static bool Logo(float height)
        {
            // d_ marks the image for the dark skin, as on the editor's own icons. Both import 256 pixels
            // wide: drawn from their full size, the edges come out jagged.
            string name = EditorGUIUtility.isProSkin ? "d_AlmediaLogo.png" : "AlmediaLogo.png";
            var logo = AssetDatabase.LoadAssetAtPath<Texture2D>(ImageFolder + name);
            if (logo == null) return false;

            float width = height * logo.width / logo.height;
            var rect = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            if (Repainting) GUI.DrawTexture(rect, logo, ScaleMode.ScaleToFit);
            return true;
        }

        #endregion

        #region Headers

        /// <summary>
        /// A section header across the window, like the editor's own foldout headers. Returns whether
        /// the section is open; one that cannot fold is always open.
        /// </summary>
        internal static bool Header(bool open, string title, bool foldable = true)
        {
            var p = Colors;
            var rect = GUILayoutUtility.GetRect(0, 22, GUILayout.ExpandWidth(true));
            var full = new Rect(rect.x - BodyPadding, rect.y, rect.width + 2 * BodyPadding, rect.height);
            Fill(full, p.Header);
            // At the top of a window the band's own line is above it already.
            if (rect.y > 0) Fill(new Rect(full.x, full.y, full.width, 1), p.HeaderLine);

            float x = rect.x;
            if (foldable)
            {
                Arrow(rect, x - 2, open);
                x += 14;
            }
            GUI.Label(new Rect(x, rect.y + 1, rect.xMax - x, rect.height), title, Style.HeaderTitle);

            if (foldable && Clicked(full)) open = !open;
            return open || !foldable;
        }

        /// <summary>A file in a section: arrow, the file's icon and path, and Open. Returns whether it is open.</summary>
        /// <param name="note">Shown after the path, or null.</param>
        internal static bool FileRow(bool open, string path, string note, out bool openFile)
        {
            var rect = GUILayoutUtility.GetRect(0, 22, GUILayout.ExpandWidth(true));
            var button = new Rect(rect.xMax - EditorStyles.helpBox.margin.right - 52, rect.y + 2, 52, 18);
            openFile = GUI.Button(button, new GUIContent("Open", "Open the file"), EditorStyles.miniButton);

            Arrow(rect, rect.x - 2, open);
            float x = rect.x + 14;
            var icon = AssetDatabase.GetCachedIcon(path);
            if (icon != null)
            {
                if (Repainting) GUI.DrawTexture(new Rect(x, rect.center.y - 8, 16, 16), icon, ScaleMode.ScaleToFit);
                x += 20;
            }
            var label = new GUIContent(note == null ? path : $"{path} ({note})");
            float width = Mathf.Max(0, button.x - 8 - x);
            // A path too long for the row loses its end, the file name.
            if (Repainting && Style.Path.CalcSize(label).x > width) label.tooltip = label.text;
            GUI.Label(new Rect(x, rect.y, width, rect.height), label, Style.Path);

            if (Clicked(new Rect(rect.x, rect.y, button.x - rect.x, rect.height))) open = !open;
            return open;
        }

        /// <summary>A section title in the Inspector.</summary>
        internal static void Heading(string title)
        {
            GUILayout.Space(6);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            Fill(GUILayoutUtility.GetRect(0, 1, GUILayout.ExpandWidth(true)), Colors.HeaderLine);
            GUILayout.Space(4);
        }

        #endregion

        #region Code

        internal static void BeginCode()
        {
            var rect = EditorGUILayout.BeginVertical(Style.CodeBox);
            Frame(rect, Colors.Code, Colors.CodeLine, 3);
        }

        internal static void EndCode() => EditorGUILayout.EndVertical();

        /// <summary>One line of code with its number and a sign. Returns true when the number was clicked.</summary>
        /// <param name="line">1-based, or 0 for a row without the number column.</param>
        internal static bool DiffRow(int line, char sign, string code, Row kind)
        {
            var p = Colors;
            var s = Style;
            var rect = EditorGUILayout.BeginHorizontal();
            Fill(rect, kind == Row.Removed ? p.RemovedRow : kind == Row.Added ? p.AddedRow : kind == Row.Flagged ? p.FlaggedRow : Color.clear);

            bool clicked = false;
            if (line > 0)
            {
                Fill(new Rect(rect.x, rect.y, GutterWidth, rect.height), p.Gutter);
                Fill(new Rect(rect.x + GutterWidth - 1, rect.y, 1, rect.height), p.GutterLine);
                clicked = GUILayout.Button(new GUIContent(line.ToString(), "Open the file at this line"), s.Gutter, GUILayout.Width(GutterWidth));
                if (Event.current.type != EventType.Layout)
                {
                    var number = GUILayoutUtility.GetLastRect();
                    Hover(number);
                    if (Repainting) EditorGUIUtility.AddCursorRect(number, MouseCursor.Link);
                }
            }
            else GUILayout.Space(4);
            GUILayout.Label(sign.ToString(), s.SignText[(int)kind], GUILayout.Width(SignWidth));
            GUILayout.Label(code, s.CodeText[(int)kind]);
            EditorGUILayout.EndHorizontal();
            return clicked;
        }

        /// <summary>Marks lines left out between two rows.</summary>
        internal static void Fold()
        {
            var p = Colors;
            var rect = GUILayoutUtility.GetRect(0, 15, GUILayout.ExpandWidth(true));
            Fill(rect, p.Fold);
            Fill(new Rect(rect.x, rect.y, rect.width, 1), p.FoldLine);
            Fill(new Rect(rect.x, rect.yMax - 1, rect.width, 1), p.FoldLine);
            GUI.Label(rect, "···", Style.FoldText);
        }

        #endregion
    }
}
