using UnityEngine;
using UnityEngine.InputSystem;

namespace BadmintonFight
{
    public sealed partial class BadmintonSeason
    {
        private enum Overlay { None, Menu, Pause, Settings }
        private enum Shot { None, Normal, Lob, Smash }
        private Overlay overlay;
        private Texture2D reference, players;
        private bool rallyExplained;
        private int speed = 1;
        private int stickId = -1;
        private Vector2 stick, feet, landing, rival, launch;
        private float nextDelay;
        private bool lob;
        private bool OnCourt => mode == ScreenMode.Match || mode == ScreenMode.Steps ||
            mode == ScreenMode.Smash || mode == ScreenMode.Rally;
        private int DrillLength => mode == ScreenMode.Rally ? 20 : 5;
        private static readonly Vector2 StickCenter = new Vector2(205, 677);
        private static readonly Color Navy = new Color32(21, 48, 79, 255);
        private static readonly Color Cream = new Color32(255, 248, 233, 255);
        private static readonly string[] Speeds = { "ゆっくり", "ふつう", "速い" };
        private static readonly ScreenMode[] Drills = { ScreenMode.Steps, ScreenMode.Smash, ScreenMode.Rally };

        private static string DrillName(ScreenMode drill) =>
            drill == ScreenMode.Steps ? "ステップ" : drill == ScreenMode.Rally ? "ラリー" : "スマッシュ";

        private void OnEnable()
        {
            reference = Resources.Load<Texture2D>("BadmintonFight/Season/mihon");
            players = Resources.Load<Texture2D>("BadmintonFight/Season/Players");
            intro.loopPointReached -= FinishIntro;
            intro.errorReceived -= IntroError;
            intro.loopPointReached += FinishIntro;
            intro.errorReceived += IntroError;
            if (Application.isMobilePlatform)
            {
                Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
                Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
        }

        private static Matrix4x4 ViewMatrix(float width, float height)
        {
            Rect safe = Screen.safeArea;
            float scale = Mathf.Min(safe.width / width, safe.height / height);
            Vector3 origin = new Vector3(safe.center.x - width * scale / 2,
                Screen.height - safe.center.y - height * scale / 2, 0);
            return Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one * scale);
        }

        private void ResetCourt()
        {
            feet = new Vector2(730, 795);
            rival = new Vector2(980, 385);
            landing = feet;
            overlay = Overlay.None;
            stickId = -1;
            stick = Vector2.zero;
            between = 0.95f;
            time = 0;
            duration = 1;
            nextDelay = 0;
            returning = false;
            pointNotice = "READY";
        }

        private void Serve()
        {
            time = 0;
            returning = false;
            launch = rival + new Vector2(-76, -122);
            landing = new Vector2(Random.Range(600, 1070), Random.Range(580, 847));
            if (mode == ScreenMode.Smash)
                landing = feet;
            else if (mode == ScreenMode.Steps && Vector2.Distance(feet, landing) < 160)
                landing.x = feet.x > 835 ? 605 : 1065;
            duration = mode == ScreenMode.Match ? 2.15f - 0.14f * progress.Stage - 0.1f * tier + nextDelay : 1.85f;
            nextDelay = 0;
            pointNotice = "";
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && OnCourt)
                overlay = Overlay.Pause;
        }

        private void UpdateCourt()
        {
            Vector2 move = Vector2.zero;
            Shot shot = Shot.None;
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) move.x--;
                if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) move.x++;
                if (keys.upArrowKey.isPressed || keys.wKey.isPressed) move.y--;
                if (keys.downArrowKey.isPressed || keys.sKey.isPressed) move.y++;
                if (keys.spaceKey.wasPressedThisFrame) shot = Shot.Normal;
                if (keys.lKey.wasPressedThisFrame) shot = Shot.Lob;
                if (keys.leftShiftKey.wasPressedThisFrame || keys.rightShiftKey.wasPressedThisFrame) shot = Shot.Smash;
                if (keys.escapeKey.wasPressedThisFrame)
                    overlay = overlay == Overlay.None ? Overlay.Pause : Overlay.None;
            }
            var inverse = ViewMatrix(1672, 941).inverse;
            stick = Vector2.zero;
            bool touched = false;
            if (Touchscreen.current != null)
            {
                foreach (var finger in Touchscreen.current.touches)
                {
                    if (!finger.press.isPressed && !finger.press.wasPressedThisFrame) continue;
                    touched = true;
                    ReadPointer(finger.touchId.ReadValue(), finger.position.ReadValue(), finger.press.wasPressedThisFrame, inverse, ref shot);
                }
            }
            var mouse = Mouse.current;
            if (!touched && mouse != null && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame))
                ReadPointer(0, mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame, inverse, ref shot);
            if (!OnCourt || overlay != Overlay.None) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.08f);
            if (stick.sqrMagnitude > 0.01f) move = stick;
            if (mode != ScreenMode.Smash)
            {
                feet += Vector2.ClampMagnitude(move, 1) * (dt * 510);
                feet.x = Mathf.Clamp(feet.x, 573, 1099);
                feet.y = Mathf.Clamp(feet.y, 562, 858);
            }
            if (between > 0)
            {
                between -= dt;
                if (between <= 0) Serve();
                return;
            }
            time += dt * (mode == ScreenMode.Match ? 1 : 0.75f + speed * 0.25f);
            if (returning)
            {
                if (time >= duration) Serve();
                return;
            }
            if (time >= duration)
            {
                if (mode == ScreenMode.Match) AwardPoint(false, "シャトルが落ちた");
                else FinishDrillAttempt(false);
                return;
            }
            if (mode == ScreenMode.Steps)
            {
                if (Vector2.Distance(feet, landing) <= 78) FinishDrillAttempt(true);
            }
            else if (shot != Shot.None) Hit(shot);
        }

        private bool InReach => Vector2.Distance(feet, landing) <= 105;
        private float Window => mode == ScreenMode.Match ? 0.66f - Mathf.Min(0.12f, 0.025f * progress.StepSkill) : 0.68f;

        private void Hit(Shot shot)
        {
            float timing = time / duration;
            bool valid = InReach && timing >= Window;
            if (mode != ScreenMode.Match)
            {
                FinishDrillAttempt(valid);
                return;
            }
            if (shot == Shot.Smash && progress.Gauge < 100)
            {
                pointNotice = "ゲージ不足";
                return;
            }
            if (!valid)
            {
                AwardPoint(false, InReach ? "早すぎた！" : "届かなかった！");
                return;
            }
            if (shot == Shot.Smash)
            {
                progress.UseSmash();
                AwardPoint(true, "スマッシュ成功！");
                return;
            }
            progress.RallyCharge();
            lob = shot == Shot.Lob;
            if (!lob && timing >= 0.87f - Mathf.Min(0.09f, 0.018f * progress.SmashSkill))
            {
                AwardPoint(true, "ナイスショット！");
                return;
            }
            launch = ShuttlePosition();
            rival.x = 1672 - landing.x;
            nextDelay = lob ? 0.45f : 0;
            returning = true;
            time = 0;
            duration = lob ? 0.95f : 0.48f;
            pointNotice = lob ? "ロブ！" : "返球！";
        }

        private void ReadPointer(int id, Vector2 screen, bool down, Matrix4x4 inverse, ref Shot shot)
        {
            Vector2 pos = inverse.MultiplyPoint3x4(new Vector3(screen.x, Screen.height - screen.y));
            if (overlay != Overlay.None) return;
            if (down && id == stickId) stickId = -1;
            if (down && Vector2.Distance(pos, StickCenter) < 160) stickId = id;
            if (id == stickId && pos.x < 600)
                stick = Vector2.ClampMagnitude((pos - StickCenter) / 96, 1);
            if (!down) return;
            if (pos.y < 145 && pos.x >= 1400)
                overlay = pos.x < 1525 ? Overlay.Pause : Overlay.Settings;
            else if (mode != ScreenMode.Match && pos.x < 394 && pos.y < 255)
                overlay = Overlay.Menu;
            else if (mode != ScreenMode.Match && pos.x < 394 && pos.y < 375)
                speed = Mathf.Clamp(speed + (pos.x < 200 ? -1 : 1), 0, 2);
            else if (Vector2.Distance(pos, new Vector2(1457, 713)) < 157)
                shot = Shot.Normal;
            else if (mode != ScreenMode.Smash && Vector2.Distance(pos, new Vector2(1368, 457)) < 94)
                shot = Shot.Lob;
            else if (Vector2.Distance(pos, new Vector2(1560, 457)) < 94)
                shot = Shot.Smash;
        }

        private void Slice(float x, float y, float w, float h, float dx, float dy, float dw, float dh)
        {
            GUI.DrawTextureWithTexCoords(new Rect(dx, dy, dw, dh), reference,
                new Rect(x / 1672, 1 - (y + h) / 941, w / 1672, h / 941));
        }

        private static void Round(float x, float y, float w, float h, Color color, float border = 0)
        {
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0, color, border, Mathf.Min(w, h) / 2);
        }

        private void Center(float x, float y, float w, float h, string value, int size, Color color)
        {
            label.alignment = TextAnchor.MiddleCenter;
            label.fontStyle = FontStyle.Bold;
            label.fontSize = size;
            label.wordWrap = false;
            label.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, h), value, label);
        }

        private void DrawPlay()
        {
            if (Event.current.type == EventType.Repaint)
            {
                // The two side panels in the supplied artwork are the control surfaces.
                Slice(0, 0, 406, 941, 0, 0, 406, 941);
                Slice(1265, 0, 407, 941, 1265, 0, 407, 941);
                DrawCourt();
                DrawControls();
            }
            if (overlay != Overlay.None)
                DrawOverlay();
        }

        private void DrawControls()
        {
            bool match = mode == ScreenMode.Match;
            if (match)
            {
                Fill(46, 92, 317, 254, Cream);
                Center(46, 100, 317, 61, Cups[progress.Stage], 35, Navy);
                Center(46, 168, 317, 44, "スマッシュ " + progress.Gauge + "%", 28, Navy);
                Round(66, 226, 274, 21, Soft);
                if (progress.Gauge > 0) Round(66, 226, 2.74f * progress.Gauge, 21, Court);
                Center(46, 268, 317, 56, "5点先取", 32, Navy);
            }
            else
            {
                Fill(102, 155, 157, 50, new Color32(156, 244, 198, 255));
                Center(99, 151, 163, 60, DrillName(mode), 30, Navy);
                Fill(131, 291, 151, 50, new Color32(156, 244, 198, 255));
                Center(131, 291, 151, 50, Speeds[speed], 30, Navy);
            }
            Fill(1307, 169, 318, 95, Cream);
            string score = match ? $"僕  {playerScore}  −  {opponentScore}  相手" : $"{DrillName(mode)}　{successes} / {DrillLength}";
            Center(1305, 166, 322, 54, score, 31, Navy);
            Round(1314, 230, 308, 26, Soft);
            float fraction = match ? playerScore / 5f : successes / (float)DrillLength;
            if (fraction > 0) Round(1314, 230, 308 * fraction, 26, new Color32(18, 199, 119, 255));
            if (!match)
            {
                Round(1306, 293, 320, 52, Cream);
                Center(1306, 293, 320, 52, $"挑戦　{attempts + 1} / {DrillLength}", 28, Navy);
            }
            if (stick.sqrMagnitude > 0.01f)
            {
                Round(143, 615, 124, 124, new Color32(222, 182, 142, 255));
                Round(144 + stick.x * 75, 616 + stick.y * 75, 122, 122, new Color32(53, 137, 249, 255));
            }
            if (mode == ScreenMode.Steps || mode == ScreenMode.Smash)
            {
                Round(1282, 370, 173, 175, new Color(0, 0, 0, 0.45f));
                if (mode == ScreenMode.Steps)
                {
                    Round(1474, 370, 173, 175, new Color(0, 0, 0, 0.45f));
                    Round(1316, 569, 284, 286, new Color(0, 0, 0, 0.45f));
                }
                Round(35, 402, 340, 86, Cream);
                Center(35, 402, 340, 86, mode == ScreenMode.Steps ? "移動だけでOK" : "その場で打とう", 32, Navy);
            }
        }

        private void DrawCourt()
        {
            Fill(406, 0, 859, 941, new Color32(0, 131, 56, 255));
            foreach (int x in CourtColumns)
                Fill(x, 52, 6, 839, Color.white);
            foreach (int y in CourtRows)
                Fill(477, y, 718, 6, Color.white);
            Fill(834, 52, 6, 308, Color.white);
            Fill(834, 530, 6, 361, Color.white);
            for (int x = 479; x < 1185; x += 32)
                Fill(x, 445, 21, 5, Color.white);

            bool active = between <= 0 && !returning;
            float phase = Mathf.Clamp01(time / duration);
            bool ready = active && mode != ScreenMode.Steps && phase >= Window && InReach;
            Color cue = ready ? Mint : new Color32(255, 232, 64, 255);
            DrawAthlete(rival, false);
            Round(feet.x - 90, feet.y - 22, 180, 44, Color.cyan, 5);
            if (active)
            {
                float radius = 80 + 10 * Mathf.Sin(phase * 20);
                Round(landing.x - radius, landing.y - 33, radius * 2, 66, cue, 7);
            }
            DrawAthlete(feet, true);
            if (between <= 0 && mode != ScreenMode.Steps)
            {
                Vector2 pos = ShuttlePosition();
                for (int i = 1; i <= 12; i++)
                {
                    Vector2 trail = ShuttlePosition(i * 0.012f);
                    Round(trail.x, trail.y, 15 - i, 15 - i, new Color(1, 1, 0.8f, 0.75f - i * 0.05f));
                }
                Matrix4x4 matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(returning ? 155 : -23, pos);
                Round(pos.x - 16, pos.y - 31, 32, 27, Color.white);
                Round(pos.x - 10, pos.y - 11, 20, 18, Gold);
                GUI.matrix = matrix;
            }

            string hint = pointNotice;
            if (active && hint.Length == 0)
                hint = mode == ScreenMode.Steps || !InReach ? "黄色い輪へ移動" : ready ? "今だ！" : "引きつけて…";
            Round(606, 409, 460, 75, Navy);
            Center(606, 409, 460, 75, hint, 34, ready ? Mint : Color.white);
            if (active)
            {
                Round(570, 899, 532, 30, Navy);
                if (mode == ScreenMode.Steps)
                    Round(575, 904, 522 * (1 - phase), 20, Gold);
                else
                {
                    Round(575 + 522 * Window, 904, 522 * (1 - Window), 20, Mint);
                    Round(569 + 522 * phase, 892, 14, 43, Gold);
                }
            }
        }

        private static readonly int[] CourtColumns = { 477, 523, 1143, 1189 };
        private static readonly int[] CourtRows = { 52, 108, 354, 528, 830, 886 };

        private Vector2 ShuttlePosition(float offset = 0)
        {
            float t = Mathf.Clamp01(time / duration - offset);
            Vector2 end = returning ? rival + new Vector2(-76, -122) : landing;
            Vector2 pos = Vector2.Lerp(launch, end, t);
            pos.y -= (returning && lob ? 225 : 108) * Mathf.Sin(t * Mathf.PI);
            return pos;
        }

        private void DrawAthlete(Vector2 foot, bool blue)
        {
            float w = blue ? 272 : 242;
            float h = w * 4 / 3;
            Round(foot.x - 85, foot.y - 15, 170, 34, new Color(0, 0, 0, 0.22f));
            GUI.DrawTextureWithTexCoords(new Rect(foot.x - w / 2, foot.y - h * 0.93f, w, h),
                players, new Rect(blue ? 0 : 0.5f, 0, 0.5f, 1));
        }

        private void DrawOverlay()
        {
            Fill(0, 0, 1672, 941, new Color(0, 0, 0, 0.58f));
            Fill(490, 140, 692, 660, Cream);
            if (overlay == Overlay.Menu)
            {
                Center(500, 173, 672, 70, "練習を選択", 42, Navy);
                Center(500, 247, 672, 54, "種目を変えると練習は最初からです", 27, Navy);
                for (int i = 0; i < Drills.Length; i++)
                {
                    ScreenMode drill = Drills[i];
                    if (Action(560, 323 + i * 102, 552, 84, DrillName(drill), mode == drill ? Gold : Mint))
                    {
                        overlay = Overlay.None;
                        if (mode != drill) SelectDrill(drill);
                        return;
                    }
                }
            }
            else if (overlay == Overlay.Settings)
            {
                Center(500, 180, 672, 72, "設定", 42, Navy);
                Center(500, 280, 672, 65, $"BGM　{Mathf.RoundToInt(music.volume * 100)}%", 34, Navy);
                if (Action(560, 370, 260, 86, "音量を下げる", Soft))
                    music.volume = Mathf.Max(0, music.volume - 0.15f);
                if (Action(852, 370, 260, 86, "音量を上げる", Mint))
                    music.volume = Mathf.Min(1, music.volume + 0.15f);
                Center(500, 480, 672, 120, "ロブで時間を稼ぎ、ゲージ満タンでスマッシュ！", 25, Navy);
            }
            else
            {
                Center(500, 210, 672, 80, "一時停止", 42, Navy);
                if (Action(560, 300, 552, 86, "セーブ", Mint))
                {
                    OpenSave();
                    return;
                }
                if (mode != ScreenMode.Match && Action(560, 405, 552, 95, "練習を中断して部活動へ", Gold))
                {
                    mode = ScreenMode.Club;
                    overlay = Overlay.None;
                    return;
                }
            }
            if (Action(560, 664, 552, 90, "プレイに戻る", Mint))
                overlay = Overlay.None;
        }
    }
}
