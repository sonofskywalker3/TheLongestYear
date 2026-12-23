using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Integration;

namespace TheLongestYear.UI
{
    /// <summary>
    /// Year 2: who joins the farmer this season (Jeff picked the layout, 2026-12-23): the villager under the
    /// cursor large on the left with the team so far, everyone else in a list on the right. A villager is
    /// marked first and asked for with the button. It cannot be closed without a pick.
    /// </summary>
    internal sealed class TeammatePickMenu : IClickableMenu, INarratedMenu
    {
        private const int MostWidth = 1040, MostHeight = 670, ScreenMargin = 24;
        private const int Pad = 36, TitleHeight = 60, ButtonHeight = 60, ButtonPadX = 28, Gap = 12;
        private const int DetailWidth = 352, BoxPad = 20, RowHeight = 70, FaceScale = 3;
        private const int PortraitSize = 64, PortraitScale = 3, NameColumn = 100, HeartsColumn = 260;
        private const int HeartsShown = 10, HeartStep = 24, HeartScale = 3;
        private const int ButtonId = 1000, ArrowSize = 44;
        private const int Up = 0, Right = 1, Down = 2, Left = 3;

        private static readonly Rectangle Box = new(0, 256, 60, 60);
        private static readonly Rectangle FullHeart = new(211, 428, 7, 6), EmptyHeart = new(218, 428, 7, 6);
        private static readonly Rectangle UpArrow = new(421, 459, 11, 12), DownArrow = new(421, 472, 11, 12);

        private readonly Func<string, bool> _pick;
        private readonly List<NPC> _people;
        private readonly List<NPC> _team;
        private readonly string _title;
        private readonly List<ClickableComponent> _rows = new();
        private ClickableComponent _button;
        private Rectangle _detail, _list, _upArrow, _downArrow;
        private int _first;
        private int _marked;
        private bool _done;

        /// <summary>False until A and the left mouse button have been seen released, so the press that picked
        /// the week's theme cannot also pick a teammate.</summary>
        private bool _armed;

        public TeammatePickMenu(IEnumerable<NPC> people, IEnumerable<NPC> team, string season, Func<string, bool> pick)
        {
            _people = people.ToList();
            _team = team.ToList();
            _pick = pick;
            _title = Strings.Get("year2.pick.title", new Dictionary<string, string> { ["season"] = season });
            Layout();
            Snap(_rows[0]);
        }

        // ---------- layout ----------

        private void Layout()
        {
            width = Math.Min(MostWidth, Game1.uiViewport.Width - ScreenMargin * 2);
            height = Math.Min(MostHeight, Game1.uiViewport.Height - ScreenMargin * 2);
            xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
            yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;

            string label = Strings.Get("year2.pick.button");
            int buttonWidth = (int)Game1.smallFont.MeasureString(label).X + ButtonPadX * 2;
            _button = new ClickableComponent(new Rectangle(xPositionOnScreen + (width - buttonWidth) / 2,
                yPositionOnScreen + height - Pad / 2 - ButtonHeight, buttonWidth, ButtonHeight), "ask", label) { myID = ButtonId };

            int top = yPositionOnScreen + Pad / 2 + TitleHeight, tall = _button.bounds.Y - Gap - top;
            _detail = new Rectangle(xPositionOnScreen + Pad, top, DetailWidth, tall);
            _list = new Rectangle(_detail.Right + Gap, top, xPositionOnScreen + width - Pad - _detail.Right - Gap, tall);
            _upArrow = new Rectangle(_list.Right - ArrowSize / 2, _list.Y, ArrowSize, ArrowSize + 4);
            _downArrow = new Rectangle(_list.Right - ArrowSize / 2, _list.Bottom - ArrowSize - 4, ArrowSize, ArrowSize + 4);

            _rows.Clear();
            int shown = Math.Clamp((_list.Height - BoxPad) / RowHeight, 1, Math.Max(1, _people.Count));
            for (int i = 0; i < shown; i++)
                _rows.Add(new ClickableComponent(new Rectangle(_list.X + BoxPad / 2, _list.Y + BoxPad / 2 + i * RowHeight,
                    _list.Width - BoxPad - ArrowSize / 2, RowHeight), "row-" + i) { myID = i });
            allClickableComponents = new List<ClickableComponent>(_rows) { _button };
            _first = Math.Clamp(_first, 0, LastFirst);
        }

        private int LastFirst => Math.Max(0, _people.Count - _rows.Count);

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            int id = currentlySnappedComponent?.myID ?? 0;
            Layout();
            Show(_marked);
            Snap(id == ButtonId ? _button : _rows[_marked - _first]);
        }

        /// <summary>Keep the list built in <see cref="Layout"/>: the base finds public fields only.</summary>
        public override void populateClickableComponentList()
        {
        }

        // ---------- moving and marking ----------

        private void Snap(ClickableComponent to)
        {
            currentlySnappedComponent = to;
            if (GameMovesSnap) snapCursorToCurrentSnappedComponent();
        }

        /// <summary>Scroll only as far as it takes to have this villager on the page.</summary>
        private void Show(int index)
            => _first = Math.Clamp(_first, Math.Max(0, index - _rows.Count + 1), Math.Min(LastFirst, index));

        private void Mark(int index)
        {
            index = Math.Clamp(index, 0, _people.Count - 1);
            if (index != _marked) Game1.playSound("shiny4");
            _marked = index;
            Show(index);
        }

        private void Scroll(int rows)
        {
            int before = _first;
            _first = Math.Clamp(_first + rows, 0, LastFirst);
            if (_first != before) Game1.playSound("shwip");
        }

        public override void applyMovementKey(int direction)
        {
            bool onButton = currentlySnappedComponent == _button;
            if (direction is Left or Right) return;
            if (onButton)
            {
                if (direction != Up) return;
                Show(_marked);
                Snap(_rows[_marked - _first]);
                return;
            }
            if (direction == Down && _marked == _people.Count - 1)
            {
                Snap(_button);
                Game1.playSound("shiny4");
                return;
            }
            Mark(_marked + (direction == Down ? 1 : -1));
            Snap(_rows[_marked - _first]);
        }

        // ---------- input ----------

        private static bool GameMovesSnap => Game1.options.snappyMenus && Game1.options.gamepadControls;

        public override bool readyToClose() => false;

        /// <summary>The menu handles A itself, so the game sends no emulated clicks for it.</summary>
        public override bool areGamePadControlsImplemented() => true;

        public override void receiveKeyPress(Keys key)
        {
            if (key != Keys.Escape) base.receiveKeyPress(key);
        }

        public override void receiveGamePadButton(Buttons b)
        {
            switch (b)
            {
                case Buttons.A when !GameMovesSnap:
                    receiveLeftClick(Game1.getMouseX(), Game1.getMouseY());
                    return;
                case Buttons.A when currentlySnappedComponent == _button:
                    Ask();
                    return;
                case Buttons.A:
                    // The villager is marked already: on to the button, which asks.
                    if (!_armed) return;
                    Snap(_button);
                    Game1.playSound("smallSelect");
                    return;
                case Buttons.B when currentlySnappedComponent == _button:
                    applyMovementKey(Up);
                    return;
                case Buttons.B:
                case Buttons.Back:
                    return;
                case Buttons.LeftShoulder:
                case Buttons.RightShoulder:
                    Mark(_marked + (b == Buttons.LeftShoulder ? -_rows.Count : _rows.Count));
                    Snap(_rows[_marked - _first]);
                    return;
                // With controller-style menus on, the game sends these as movement keys itself.
                case Buttons.DPadUp or Buttons.LeftThumbstickUp:
                    if (!GameMovesSnap) applyMovementKey(Up);
                    return;
                case Buttons.DPadDown or Buttons.LeftThumbstickDown:
                    if (!GameMovesSnap) applyMovementKey(Down);
                    return;
            }
            base.receiveGamePadButton(b);
        }

        public override void receiveScrollWheelAction(int direction) => Scroll(direction > 0 ? -1 : 1);

        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (!_armed) return;
            if (_upArrow.Contains(x, y)) Scroll(-1);
            else if (_downArrow.Contains(x, y)) Scroll(1);
            else if (_button.containsPoint(x, y)) Ask();
            else if (_rows.FindIndex(r => r.containsPoint(x, y)) is >= 0 and int row)
            {
                Mark(_first + row);
                currentlySnappedComponent = _rows[row];
            }
        }

        public override void update(GameTime time)
        {
            base.update(time);
            _armed |= !Game1.input.GetGamePadState().IsButtonDown(Buttons.A) && Game1.input.GetMouseState().LeftButton == ButtonState.Released;
        }

        private void Ask()
        {
            if (_done || !_armed || !_pick(_people[_marked].Name)) return;
            _done = true;
            Game1.playSound("junimoMeep1");
            exitThisMenu(playSound: false);
        }

        /// <summary>Debug bridge: mark a villager, and ask when <paramref name="ask"/>. False if they are not listed.</summary>
        internal bool Drive(string name, bool ask)
        {
            int index = _people.FindIndex(n => n.Name == name);
            if (index < 0) return false;
            Mark(index);
            Snap(_rows[_marked - _first]);
            _armed = true;
            if (ask) Ask();
            return true;
        }

        // ---------- screen reader ----------

        public string NarrationIntro() => NarrationText.Sentences(_title, Strings.Get("narrate.pick.help"));

        public object NarrationFocusKey => currentlySnappedComponent == _button ? ButtonId : _marked;

        public string NarrateFocus()
        {
            NPC who = _people[_marked];
            return currentlySnappedComponent == _button
                ? NarrationText.Sentences(_button.label, who.displayName)
                : NarrationText.Sentences(who.displayName, Strings.Get("narrate.pick.hearts", new Dictionary<string, string> { ["count"] = Hearts(who).ToString() }), Birthday(who));
        }

        // ---------- draw ----------

        private static int Hearts(NPC who) => Game1.player.getFriendshipHeartLevelForNPC(who.Name);

        private static string Birthday(NPC who)
            => string.IsNullOrEmpty(who.Birthday_Season) || !Utility.TryParseEnum(who.Birthday_Season, out StardewValley.Season season) ? ""
                : Strings.Get("year2.pick.birthday", new Dictionary<string, string>
                    { ["date"] = Utility.getSeasonNameFromNumber((int)season) + " " + who.Birthday_Day });

        public override void draw(SpriteBatch b)
        {
            b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.5f);
            drawTextureBox(b, xPositionOnScreen, yPositionOnScreen, width, height, Color.White);
            Centered(b, _title, Game1.dialogueFont, new Rectangle(xPositionOnScreen + Pad, yPositionOnScreen + Pad / 2, width - Pad * 2, TitleHeight));
            DrawBox(b, _detail);
            DrawBox(b, _list);
            DrawDetail(b, _people[_marked]);
            for (int i = 0; i < _rows.Count; i++) DrawRow(b, _rows[i].bounds, _first + i);
            if (_first > 0) b.Draw(Game1.mouseCursors, _upArrow, UpArrow, Color.White);
            if (_first < LastFirst) b.Draw(Game1.mouseCursors, _downArrow, DownArrow, Color.White);

            bool lit = GameMovesSnap ? currentlySnappedComponent == _button : _button.containsPoint(Game1.getMouseX(), Game1.getMouseY());
            drawTextureBox(b, Game1.menuTexture, Box, _button.bounds.X, _button.bounds.Y, _button.bounds.Width, _button.bounds.Height, lit ? Color.Wheat : Color.White, 1f, false);
            Centered(b, _button.label, Game1.smallFont, _button.bounds);
            drawMouse(b);
        }

        private static void DrawBox(SpriteBatch b, Rectangle at)
            => drawTextureBox(b, Game1.menuTexture, Box, at.X, at.Y, at.Width, at.Height, Color.White, 1f, false);

        private void DrawRow(SpriteBatch b, Rectangle at, int index)
        {
            NPC who = _people[index];
            if (index == _marked) b.Draw(Game1.staminaRect, at, Color.SaddleBrown * 0.2f);
            DrawFace(b, who, new Rectangle(at.X + BoxPad, at.Y, PortraitSize, at.Height));
            Vector2 name = Game1.smallFont.MeasureString(who.displayName);
            float scale = Math.Min(1f, (HeartsColumn - NameColumn - Gap) / Math.Max(1f, name.X));
            Utility.drawTextWithShadow(b, who.displayName, Game1.smallFont, new Vector2(at.X + NameColumn, at.Y + (at.Height - name.Y * scale) / 2f), Game1.textColor, scale);
            DrawHearts(b, who, at.X + HeartsColumn, at.Center.Y - FullHeart.Height * HeartScale / 2);
        }

        private void DrawDetail(SpriteBatch b, NPC who)
        {
            int portrait = PortraitSize * PortraitScale, y = _detail.Y + BoxPad + 4;
            var frame = new Rectangle(_detail.X + (_detail.Width - portrait) / 2, y, portrait, portrait);
            if (who.Portrait is { } face) b.Draw(face, frame, new Rectangle(0, 0, face.Width / 2, face.Width / 2), Color.White);
            else DrawFace(b, who, frame);
            y = frame.Bottom + Gap;
            Centered(b, who.displayName, Game1.dialogueFont, new Rectangle(_detail.X + BoxPad, y, _detail.Width - BoxPad * 2, Game1.dialogueFont.LineSpacing));
            y += Game1.dialogueFont.LineSpacing + 4;
            DrawHearts(b, who, _detail.Center.X - (HeartStep * HeartsShown - (HeartStep - FullHeart.Width * HeartScale)) / 2, y);
            y += FullHeart.Height * HeartScale + Gap;
            Centered(b, Birthday(who), Game1.smallFont, new Rectangle(_detail.X + BoxPad, y, _detail.Width - BoxPad * 2, Game1.smallFont.LineSpacing));

            // From the bottom up, so it stays inside the box on a short screen.
            int faces = _detail.Bottom - BoxPad - PortraitSize, step = PortraitSize + 4;
            int heading = faces - Game1.smallFont.LineSpacing;
            if (heading < y + Game1.smallFont.LineSpacing) return;
            Centered(b, Strings.Get("year2.pick.team"), Game1.smallFont, new Rectangle(_detail.X + BoxPad, heading, _detail.Width - BoxPad * 2, Game1.smallFont.LineSpacing));
            int x = _detail.Center.X - step * _team.Count / 2;
            foreach (NPC mate in _team)
            {
                DrawFace(b, mate, new Rectangle(x, faces, step, PortraitSize));
                x += step;
            }
        }

        private static void DrawFace(SpriteBatch b, NPC who, Rectangle room)
        {
            Rectangle face = who.getMugShotSourceRect();
            float scale = Math.Min(FaceScale, Math.Min(room.Width / (float)face.Width, room.Height / (float)face.Height));
            b.Draw(who.Sprite.Texture, new Vector2(room.Center.X - face.Width * scale / 2f, room.Center.Y - face.Height * scale / 2f), face,
                Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.9f);
        }

        private static void DrawHearts(SpriteBatch b, NPC who, int x, int y)
        {
            int hearts = Hearts(who);
            for (int i = 0; i < HeartsShown; i++)
                b.Draw(Game1.mouseCursors, new Vector2(x + i * HeartStep, y), i < hearts ? FullHeart : EmptyHeart, Color.White, 0f, Vector2.Zero, HeartScale, SpriteEffects.None, 0.9f);
        }

        private static void Centered(SpriteBatch b, string text, SpriteFont font, Rectangle room)
        {
            Vector2 size = font.MeasureString(text);
            float scale = Math.Min(1f, room.Width / Math.Max(1f, size.X));
            Utility.drawTextWithShadow(b, text, font, new Vector2(room.X + (room.Width - size.X * scale) / 2f, room.Y + (room.Height - size.Y * scale) / 2f), Game1.textColor, scale);
        }
    }
}
