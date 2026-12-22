using UnityEngine;
using UnityEngine.Video;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BadmintonFight
{
    public sealed partial class BadmintonSeason : MonoBehaviour
    {
        private enum ScreenMode { Opening, Club, School, Teammate, Tutorial, Steps, Smash, Match, Result, Growth, Ending, Intro, Rally, Title, Save }

        private static readonly string[] Seasons = { "秋 → 冬", "冬 → 春", "春 → 夏" };
        private static readonly string[] Cups = { "新人戦", "桜杯", "学生日本選手権" };
        private static readonly string[] Tiers = { "地区予選", "都道府県大会", "全国大会" };
        private static readonly string[] Lessons = { "家庭科", "数学", "保健" };
        private static readonly string[] Insights = {
            "食事の重要性に気づいた。練習後の栄養補給も意識しよう。",
            "数学の授業から練習のヒントをつかんだ。角度を意識して打ってみよう。",
            "休養と運動の関係を学んだ。疲れている日は睡眠を大切にしよう。"
        };

        private static readonly Color Ink = new Color32(13, 25, 37, 255);
        private static readonly Color Panel = new Color32(25, 45, 62, 255);
        private static readonly Color Mint = new Color32(112, 241, 197, 255);
        private static readonly Color Gold = new Color32(255, 196, 108, 255);
        private static readonly Color Soft = new Color32(177, 204, 219, 255);
        private static readonly Color Court = new Color32(24, 104, 91, 255);

        [SerializeField] private SeasonProgress progress = new SeasonProgress();
        private static readonly string[] OpeningLines =
        {
            "今日から僕も部長だ。練習頑張るぞ",
            "このゲームは、練習パート・試合パート・学校パートに分かれています。",
            "夏の学生日本選手権で勝利できるように頑張ってください。"
        };

        private ScreenMode mode;
        private int openingLine;
        private int teammateCharge;
        private Font font;
        private Texture2D portrait;
        private ScreenMode pendingDrill;
        private ScreenMode afterGrowth;
        private bool stepsExplained;
        private bool smashExplained;
        private string schoolSpeaker;
        private string schoolLine;
        private string schoolReward;
        private bool schoolMessagePending;
        private string growthTitle;
        private string growthLine;
        private string growthReward;
        private GUIStyle label;
        private GUIStyle button;
        private string notice = "今日は何に取り組もう？";
        private string pointNotice = "";
        private int attempts;
        private int successes;
        private int playerScore;
        private int opponentScore;
        private int tier;
        private float time;
        private float duration;
        private float between;
        private bool returning;
        private bool finalWon;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartGame()
        {
            if (SceneManager.GetActiveScene().path == "Assets/Scenes/SampleScene.unity")
                new GameObject("Badminton Fight!").AddComponent<BadmintonSeason>();
        }

        private AudioSource music;
        private AudioClip trainingMusic, schoolMusic, matchMusic;
        private Texture2D classroom, home;
        private VideoPlayer intro;
        private float introDeadline;
        private void LoadMedia()
        {
            const string path = "BadmintonFight/Season/";
            classroom = Resources.Load<Texture2D>(path + "class");
            home = Resources.Load<Texture2D>(path + "home");
            trainingMusic = Resources.Load<AudioClip>(path + "etude");
            schoolMusic = Resources.Load<AudioClip>(path + "learn");
            matchMusic = Resources.Load<AudioClip>(path + "game");
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.volume = 0.45f;

            intro = gameObject.AddComponent<VideoPlayer>();
            intro.playOnAwake = false;
            intro.renderMode = VideoRenderMode.APIOnly;
            intro.audioOutputMode = VideoAudioOutputMode.Direct;
            intro.clip = Resources.Load<VideoClip>(path + "001");
        }

        private void LateUpdate()
        {
            AudioClip desired = mode switch
            {
                ScreenMode.Steps or ScreenMode.Smash or ScreenMode.Rally => trainingMusic,
                ScreenMode.School => schoolMusic,
                ScreenMode.Match => matchMusic,
                _ => null
            };
            if (music.clip == desired)
                return;
            music.Stop();
            music.clip = desired;
            if (desired != null)
                music.Play();
        }

        private void BeginMatch()
        {
            mode = ScreenMode.Intro;
            introDeadline = Time.unscaledTime + 10f;
            if (intro.clip == null)
                FinishIntro(intro);
            else
                intro.Play();
        }

        private void IntroError(VideoPlayer player, string message)
        {
            Debug.LogWarning(message);
            FinishIntro(player);
        }

        private void Awake()
        {
            LoadMedia();
            SetupTitle();
            SetupEnding();
            portrait = Resources.Load<Texture2D>("BadmintonFight/boku");
            font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP", "Noto Sans JP", "Droid Sans Japanese" }, 24);
        }

        private void OnDestroy()
        {
            if (intro != null)
            {
                intro.loopPointReached -= FinishIntro;
                intro.errorReceived -= IntroError;
            }
            if (font != null)
                Destroy(font);
        }

        private void Update()
        {
            if (mode == ScreenMode.Intro && Time.unscaledTime > introDeadline)
                FinishIntro(intro);
            if (OnCourt)
                UpdateCourt();
        }

        private void SelectDrill(ScreenMode drill)
        {
            pendingDrill = drill;
            overlay = Overlay.None;
            bool explained = drill == ScreenMode.Steps ? stepsExplained :
                drill == ScreenMode.Rally ? rallyExplained : smashExplained;
            if (explained)
                StartExplainedDrill();
            else
                mode = ScreenMode.Tutorial;
        }

        private void StartExplainedDrill()
        {
            if (pendingDrill == ScreenMode.Steps)
                stepsExplained = true;
            else if (pendingDrill == ScreenMode.Rally)
                rallyExplained = true;
            else
                smashExplained = true;
            mode = pendingDrill;
            attempts = successes = 0;
            ResetCourt();
        }

        private void FinishDrillAttempt(bool success)
        {
            attempts++;
            if (success)
                successes++;
            pointNotice = success ? "成功！" : "次は落ち着いて合わせよう";
            if (attempts == DrillLength)
            {
                bool steps = mode == ScreenMode.Steps;
                int oldLevel = progress.Level;
                int oldTier = progress.Tier;
                int xp = progress.Train(steps, mode == ScreenMode.Rally ? successes / 4 : successes);
                notice = $"{DrillName(mode)}練習　{successes}/{DrillLength} 成功　経験値 +{xp}";
                string skill = steps ? "ステップ" : "スマッシュ";
                int gain = mode == ScreenMode.Rally ? successes / 4 : successes;
                string reward = gain > 0 ? $"経験値 +{xp}　　{skill} +{gain}" : $"経験値 +{xp}";
                ShowGrowth(oldLevel, oldTier, gain > 0 ? "スキルアップ！" : "練習終了",
                    $"{DrillName(mode)}練習で {successes} / {DrillLength} 回成功した。", reward, ScreenMode.Club);
                return;
            }
            between = 0.6f;
        }

        private void FinishIntro(VideoPlayer player)
        {
            if (mode != ScreenMode.Intro)
                return;
            mode = ScreenMode.Match;
            player.Stop();
            tier = progress.Tier;
            playerScore = 0;
            opponentScore = 0;
            ResetCourt();
        }

        private void AwardPoint(bool won, string reason)
        {
            pointNotice = reason;
            if (won)
                playerScore++;
            else
                opponentScore++;
            if (playerScore == 5 || opponentScore == 5)
                mode = ScreenMode.Result;
            else
                between = 0.9f;
        }

        private void NextSeason()
        {
            bool won = playerScore == 5;
            int oldLevel = progress.Level;
            int oldTier = progress.Tier;
            string completedCup = Cups[progress.Stage];
            progress.FinishCup(won);
            ScreenMode next = ScreenMode.Club;
            if (progress.Stage == Cups.Length)
            {
                finalWon = won;
                next = ScreenMode.Ending;
            }
            else
            {
                notice = won ? "勝利！ 次の大会へ向けて練習を再開した。" : "悔しさを胸に、新しい季節の練習が始まった。";
            }

            if (progress.Level > oldLevel)
                ShowGrowth(oldLevel, oldTier, "レベルアップ！", $"{completedCup}の経験が力になった。", $"経験値 +{(won ? 24 : 12)}", next);
            else if (next == ScreenMode.Ending)
                EnterEnding();
            else
                mode = next;
        }

        private void ShowGrowth(int oldLevel, int oldTier, string title, string line, string reward, ScreenMode next)
        {
            growthTitle = progress.Level > oldLevel ? $"レベルアップ！　Lv.{oldLevel} → Lv.{progress.Level}" : title;
            growthLine = line;
            growthReward = progress.Tier > oldTier ? $"{reward}　　{Tiers[progress.Tier]}に出場可能！" : reward;
            afterGrowth = next;
            mode = ScreenMode.Growth;
        }


        private void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { font = font, wordWrap = false };
                button = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter };
            }

            Matrix4x4 previous = GUI.matrix;
            Fill(0, 0, Screen.width, Screen.height, Ink);
            GUI.matrix = ViewMatrix(OnCourt ? 1672 : 1120, OnCourt ? 941 : 640);
            if (mode == ScreenMode.Title || mode == ScreenMode.Save)
            {
                if (mode == ScreenMode.Title) DrawTitle(); else DrawSave();
                GUI.matrix = previous;
                return;
            }
            if (mode == ScreenMode.Ending && finalWon)
            {
                DrawVictory();
                GUI.matrix = previous;
                return;
            }
            if (OnCourt)
            {
                DrawPlay();
                GUI.matrix = previous;
                return;
            }

            if (mode == ScreenMode.School)
                DrawBackdrop(classroom);
            else if (mode == ScreenMode.Club && progress.ActionsLeft == 0)
                DrawBackdrop(home);

            Fill(32, 25, 6, 33, Mint);
            Text(51, 21, 600, 40, "BADMINTON FIGHT!", 28, Color.white, true);
            if (mode == ScreenMode.Club)
            {
                if (Action(894, 12, 194, 54, "セーブ", Mint)) OpenSave();
            }
            else Text(809, 27, 280, 30, "部長として挑む、最後の一年", 18, Soft);
            Fill(32, 71, 1056, 1, Panel);

            switch (mode)
            {
                case ScreenMode.Intro:
                    if (intro.texture != null)
                        GUI.DrawTexture(new Rect(0, 0, 1120, 640), intro.texture, ScaleMode.ScaleToFit);
                    else
                        Text(396, 280, 600, 60, "まもなく試合開始！", 34, Gold, true);
                    if (Action(901, 563, 187, 49, "スキップ", Soft))
                        FinishIntro(intro);
                    break;
                case ScreenMode.Opening:
                    DrawOpening();
                    break;
                case ScreenMode.Club:
                    DrawClub();
                    break;
                case ScreenMode.School:
                    DrawSchool();
                    break;
                case ScreenMode.Teammate:
                    DrawTeammate();
                    break;
                case ScreenMode.Tutorial:
                    DrawTutorial();
                    break;
                case ScreenMode.Growth:
                    DrawGrowth();
                    break;
                case ScreenMode.Result:
                    DrawStory(Cups[progress.Stage] + "　" + Tiers[tier],
                        playerScore == 5 ? "勝利！" : "惜しくも敗退",
                        $"最終スコア　{playerScore} − {opponentScore}", pointNotice,
                        playerScore == 5 ? "勝利ボーナス　経験値 +24" : "出場ボーナス　経験値 +12",
                        progress.Stage == 2 ? "一年を振り返る" : "次の季節へ", NextSeason);
                    break;
                case ScreenMode.Ending:
                    DrawStory("夏・シーズン終了", "最後の夏を終えて",
                        $"最終レベル Lv.{progress.Level}　大会成績 {progress.Wins}/3 勝",
                        "授業での発見も、体育館で積み重ねた一歩も、君のプレーになった。",
                        "部長として駆け抜けた一年が、ここに幕を閉じる。", "秋からもう一度", ResetSeason);
                    break;
            }
            GUI.matrix = previous;
        }

        private void DrawOpening()
        {
            Text(32, 94, 1000, 43, "秋の体育館", 23, Gold, true);
            Text(32, 150, 1000, 65, "部長としての一年が始まる", 40, Color.white, true);

            bool isPlayer = openingLine == 0;
            bool isLast = openingLine == OpeningLines.Length - 1;
            if (!DrawDialogue(isPlayer ? "僕" : "システム", OpeningLines[openingLine],
                    "", isLast ? "練習開始" : "次へ", isPlayer ? Mint : Gold))
                return;

            if (isLast)
                SelectDrill(ScreenMode.Steps);
            else
                openingLine++;
        }

        private void DrawStory(string kicker, string title, string first, string second, string third,
            string action, System.Action onClick)
        {
            Fill(32, 101, 1056, 479, Panel);
            Fill(32, 101, 1056, 4, Gold);
            Text(72, 139, 980, 32, kicker, 21, Gold, true);
            Text(72, 190, 980, 75, title, 47, Color.white, true);
            Text(74, 301, 980, 37, first, 23, Soft);
            Text(74, 343, 980, 37, second, 23, Soft);
            Text(74, 385, 980, 37, third, 23, Soft);
            if (Action(74, 475, 315, 57, action, Mint))
                onClick();
        }

        private static void DrawBackdrop(Texture2D background)
        {
            if (background != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(0, 0, 1120, 640), background, ScaleMode.ScaleAndCrop);
            Fill(0, 0, 1120, 74, new Color32(9, 23, 40, 218));
        }

        private void DrawClub()
        {
            if (progress.ActionsLeft == 0)
            {
                string tomorrow = progress.Day == SeasonProgress.DaysPerCup
                    ? $"明日はいよいよ{Cups[progress.Stage]}。"
                    : $"{Cups[progress.Stage]}まであと{progress.DaysLeft}日。明日に備えて休もう。";
                if (DrawDialogue($"僕　/　{progress.Day}日目の夜", notice, tomorrow, "家に帰って休む", Gold))
                    EndDay();
                return;
            }
            Text(32, 90, 700, 66, "部活動　" + Seasons[progress.Stage], 39, Color.white, true);
            Text(32, 159, 1056, 36, notice, 21, Soft);
            Text(644, 106, 444, 43, $"準備 {progress.Day}/{SeasonProgress.DaysPerCup}日目　　今日の行動 あと{progress.ActionsLeft}回", 20, Mint, true);
            Fill(32, 218, 659, 332, Panel);
            Text(54, 231, 600, 50, $"{Cups[progress.Stage]}まであと{progress.DaysLeft}日", 29, Color.white, true);
            Text(54, 286, 610, 34, $"出場区分　{Tiers[progress.Tier]}　／　Lv.1 地区・Lv.3 都道府県・Lv.5 全国", 17, Gold);
            if (Action(54, 345, 292, 56, "ステップ練習", Mint))
                SelectDrill(ScreenMode.Steps);
            if (Action(369, 345, 298, 56, "スマッシュ練習", Mint))
                SelectDrill(ScreenMode.Smash);
            if (Action(54, 420, 292, 56, "学校パートへ", Soft))
                OpenSchool();
            if (Action(369, 420, 298, 56, "部員と話す", Soft))
            {
                teammateCharge = progress.TalkToTeammate();
                mode = ScreenMode.Teammate;
            }
            Text(54, 493, 616, 34, "練習・授業・会話はそれぞれ行動を1回使います。", 17, Soft);


            Fill(716, 218, 372, 332, Panel);
            Text(738, 240, 325, 54, $"Lv. {progress.Level}", 42, Color.white, true);
            Text(738, 298, 325, 30, $"経験値　{progress.Experience % 30} / 30", 19, Soft);
            Meter(738, 333, 326, progress.Experience % 30 / 30f, Mint);
            Text(738, 368, 330, 31, $"ステップ {progress.StepSkill}　　スマッシュ {progress.SmashSkill}", 19, Soft);
            Text(738, 426, 325, 33, $"スマッシュゲージ　{progress.Gauge} / 100", 19, Gold);
            Meter(738, 470, 326, progress.Gauge / 100f, Gold);
        }

        private void EndDay()
        {
            if (!progress.Rest())
                return;

            if (progress.CupDue)
                BeginMatch();
            else
                notice = "家でゆっくり休んだ。今日も部活を頑張ろう。";
        }

        private void DrawTeammate()
        {
            Text(32, 94, 1000, 62, "部員と話す", 40, Color.white, true);
            Text(32, 164, 1000, 36, $"今日の行動 あと{progress.ActionsLeft}回", 20, Soft);
            string line = progress.Stage == 0 ? "部長、最初の大会は緊張するね。お互い声をかけていこう！"
                : progress.Stage == 1 ? "新人戦のときより動きがよくなってる。桜杯も一緒に頑張ろう！"
                : "ここまで練習してきたこと、夏のコートで全部出し切ろう！";
            string reward = teammateCharge > 0 ? $"スマッシュゲージ +{teammateCharge}" : "スマッシュゲージは満タン";
            if (DrawDialogue("部員", line, reward, "次へ", Mint))
            {
                notice = "部員と話して、次の大会への気持ちを新たにした。";
                mode = ScreenMode.Club;
            }
        }

        private void OpenSchool()
        {
            mode = ScreenMode.School;
            schoolSpeaker = "部長";
            schoolLine = "今日の授業を選ぼう。練習や試合に活かせるヒントがあるかも。";
            schoolReward = "";
            schoolMessagePending = false;
        }

        private void DrawSchool()
        {
            Fill(22, 87, 1076, 123, new Color32(9, 23, 40, 188));
            Text(32, 94, 630, 62, "学校パート", 40, Color.white, true);
            Text(32, 164, 720, 36, "各授業は大会までに一度。受講すると行動を1回使います。", 20, Soft);
            Text(761, 112, 325, 37, $"スマッシュゲージ　{progress.Gauge} / 100", 20, Gold);
            Meter(764, 157, 322, progress.Gauge / 100f, Gold);
            Text(761, 171, 325, 32, $"今日の行動 あと{progress.ActionsLeft}回", 18, Mint);

            for (int i = 0; i < Lessons.Length; i++)
            {
                int x = 32 + i * 250;
                bool studied = !progress.CanStudy(i);
                if (studied || schoolMessagePending || progress.ActionsLeft == 0)
                {
                    Fill(x, 230, 226, 62, Panel);
                    Text(x + 16, 230, 194, 62, Lessons[i] + (studied ? "　受講済み" : ""), 21, Soft);
                }
                else if (Action(x, 230, 226, 62, Lessons[i] + "を受ける", Mint))
                {
                    int before = progress.Gauge;
                    progress.Study(i);
                    int added = progress.Gauge - before;
                    schoolSpeaker = "部長　/　" + Lessons[i];
                    schoolLine = Insights[i];
                    schoolReward = added > 0 ? $"スマッシュゲージ +{added}" : "スマッシュゲージは満タン";
                    schoolMessagePending = true;
                    notice = schoolLine;
                }
            }

            if (!schoolMessagePending && Action(825, 230, 263, 62, "部活動へ戻る", Soft))
                mode = ScreenMode.Club;

            if (DrawDialogue(schoolSpeaker, schoolLine, schoolReward, schoolMessagePending ? "次へ" : "", Mint))
            {
                if (progress.ActionsLeft == 0)
                {
                    mode = ScreenMode.Club;
                    return;
                }

                schoolSpeaker = "部長";
                schoolLine = "別の授業を受けるか、部活動へ戻ろう。";
                schoolReward = "";
                schoolMessagePending = false;
            }
        }

        private void DrawTutorial()
        {
            bool steps = pendingDrill == ScreenMode.Steps;
            bool rally = pendingDrill == ScreenMode.Rally;
            Text(32, 94, 1000, 62, DrillName(pendingDrill) + "練習", 40, Color.white, true);
            Fill(32, 188, 1056, 152, Panel);
            Text(58, 207, 998, 39, steps ? "左のスティックを行きたい方向にドラッグ" :
                rally ? "左手で移動、右手でショット" : "右の「スマッシュ」か「打つ」をタップ", 25, Mint, true);
            Text(58, 266, 998, 43, steps ? "指を離すと止まります。パソコンでは矢印キーでも移動できます。" :
                "黄色い輪が緑に変わったら打とう。パソコンでは Space キーでも打てます。", 22, Soft);
            string line = steps ? "黄色い輪に入ろう。全部で5回。左上の練習名をタップすると種目を選べるよ。" :
                rally ? "20球に挑戦！ 落下地点へ移動して返そう。4回成功するごとにスマッシュが1上がるよ。" :
                "5球のタイミング練習だよ。移動やゲージは必要ないよ。";
            if (DrawDialogue("練習の説明", line, "球速は左上の－と＋で調整できます。", "練習開始", Mint))
                StartExplainedDrill();
        }

        private void DrawGrowth()
        {
            Text(32, 94, 1056, 70, growthTitle, 40, Gold, true);
            Text(32, 185, 1056, 48, $"Lv.{progress.Level}　　ステップ {progress.StepSkill}　　スマッシュ {progress.SmashSkill}", 27, Color.white, true);
            Text(32, 255, 1056, 34, $"次のレベルまで　あと {30 - progress.Experience % 30} 経験値", 20, Soft);
            Meter(35, 303, 510, progress.Experience % 30 / 30f, Gold);
            if (DrawDialogue(growthTitle, growthLine, growthReward, "次へ", Gold))
            {
                if (afterGrowth == ScreenMode.Ending) EnterEnding();
                else mode = afterGrowth;
            }
        }

        private bool DrawDialogue(string speaker, string line, string reward, string action, Color accent)
        {
            Fill(32, 374, 1056, 237, accent);
            Fill(36, 378, 1048, 229, Panel);
            Fill(50, 392, 145, 201, Ink);
            if (portrait != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(54, 396, 137, 193), portrait, ScaleMode.ScaleToFit);

            Text(218, 393, 824, 39, speaker, 23, accent, true);
            Text(218, 439, 824, 62, line, 23, Color.white, wrap: true);
            Text(218, 532, 625, 48, reward, 20, accent, true);
            return action.Length > 0 && Action(870, 531, 192, 53, action, accent);
        }


        private void ResetSeason()
        {
            progress.Reset();
            openingLine = 0;
            rallyExplained = false;
            stepsExplained = false;
            smashExplained = false;
            notice = "今日は何に取り組もう？";
            mode = ScreenMode.Opening;
        }

        private void Text(float x, float y, float width, float height, string value, int size, Color color, bool bold = false, bool wrap = false)
        {
            label.fontSize = size;
            label.wordWrap = wrap;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = TextAnchor.MiddleLeft;
            label.normal.textColor = color;
            GUI.Label(new Rect(x, y, width, height), value, label);
        }

        private bool Action(float x, float y, float width, float height, string value, Color color)
        {
            Rect area = new Rect(x, y, width, height);
            Fill(x, y, width, height, area.Contains(Event.current.mousePosition) ? Color.white : color);
            button.fontSize = 21;
            button.fontStyle = FontStyle.Bold;
            button.normal.textColor = Ink;
            button.hover.textColor = Ink;
            button.active.textColor = Ink;
            return GUI.Button(area, value, button);
        }

        private static void Meter(float x, float y, float width, float fraction, Color color, bool background = true)
        {
            if (background)
                Fill(x, y, width, 8, Ink);
            Fill(x, y, width * Mathf.Clamp01(fraction), 8, color);
        }

        private static void Fill(float x, float y, float width, float height, Color color)
        {
            if (Event.current.type != EventType.Repaint || width <= 0)
                return;
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
