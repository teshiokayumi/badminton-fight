using System;
using UnityEngine;
using UnityEngine.Video;

namespace BadmintonFight
{
    public sealed partial class BadmintonSeason
    {
        private const string SaveKey = "badminton.season.save.v1";
        private VideoPlayer titlePlayer;
        private Texture2D titleStill;
        private bool titleReady, titleWaiting, saved;
        private ScreenMode saveFrom;
        private SaveData slot;
        private string saveMessage;

        [Serializable]
        private sealed class SaveData
        {
            public int version;
            public string date;
            public ScreenMode screen;
            public SeasonProgress progress;
            public bool stepsExplained, smashExplained, rallyExplained, returning, lob;
            public bool finalLost; // Absent in older saves, whose only savable ending was a win.
            public int attempts, successes, playerScore, opponentScore, tier, speed;
            public float time, duration, between, nextDelay;
            public Vector2 feet, landing, rival, launch;
            public string notice, pointNotice;
        }

        private void SetupTitle()
        {
            titleStill = Resources.Load<Texture2D>("BadmintonFight/Season/TitleStill");
            titlePlayer = AddMovie("title");
            titlePlayer.loopPointReached += EndTitleMovie;
            titlePlayer.errorReceived += TitleError;
            // Browsers block movies with sound until the player has pressed something.
            titleWaiting = Application.platform == RuntimePlatform.WebGLPlayer;
            EnterTitle();
        }

        private void EnterTitle()
        {
            slot = ReadSlot();
            mode = ScreenMode.Title;
            titleReady = false;
            if (!titleWaiting) titlePlayer.Play();
        }

        private void TitleError(VideoPlayer player, string message)
        {
            Debug.LogWarning(message);
            EndTitleMovie(player);
        }

        private void EndTitleMovie(VideoPlayer player)
        {
            titleReady = true;
            player.Stop();
        }

        private void DrawTitle()
        {
            Texture frame = titleReady || titleWaiting || !HasPicture(titlePlayer) ? titleStill : titlePlayer.texture;
            if (frame != null)
                GUI.DrawTexture(new Rect(0, 0, 1120, 640), frame, ScaleMode.ScaleToFit);
            if (titleWaiting)
            {
                if (Action(380, 541, 360, 70, "タップしてスタート", Gold))
                {
                    titleWaiting = false;
                    titlePlayer.Play();
                }
                return;
            }
            if (!titleReady)
            {
                if (Action(912, 560, 176, 58, "スキップ", Soft)) EndTitleMovie(titlePlayer);
                return;
            }
            if (Action(96, 541, 292, 70, "はじめる", Mint))
                ResetSeason();
            bool enabled = GUI.enabled;
            GUI.enabled = slot != null;
            if (Action(414, 541, 292, 70, "つづきから", slot != null ? Gold : Soft))
                RestoreSlot();
            GUI.enabled = enabled;
            if (Action(732, 541, 292, 70, "ゲームを終わる", Soft))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        private static SaveData ReadSlot()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
                if (data == null || data.version != 1 || data.progress == null) return null;
                if (data.screen == ScreenMode.Ending) return data.progress.IsFinished ? data : null;
                if (!data.progress.IsPlayable) return null;
                switch (data.screen)
                {
                    case ScreenMode.Club:
                    case ScreenMode.Match:
                    case ScreenMode.Steps:
                    case ScreenMode.Smash:
                    case ScreenMode.Rally:
                        return data;
                    default:
                        return null;
                }
            }
            catch (ArgumentException) { return null; }
        }

        private void OpenSave()
        {
            saveFrom = mode;
            mode = ScreenMode.Save;
            slot = ReadSlot();
            saved = false;
            saveMessage = slot == null ? "この端末に進行を保存します。" : "保存すると、前回のデータを上書きします。";
        }

        private void DrawSave()
        {
            Text(48, 45, 1000, 68, "セーブ", 42, Color.white, true);
            Fill(48, 151, 1024, 300, Panel);
            Text(82, 171, 960, 51, SaveSummary(progress, "準備 "), 28, Mint, true);
            string location = saveFrom == ScreenMode.Ending ? $"{Cups[Cups.Length - 1]}　{(finalWon ? "勝利" : "敗退")}" :
                saveFrom == ScreenMode.Match ? $"試合中　{playerScore} − {opponentScore}" :
                saveFrom == ScreenMode.Club ? $"部活動　残り行動 {progress.ActionsLeft}回" : $"{DrillName(saveFrom)}練習　{attempts}回終了";
            Text(82, 235, 960, 41, location, 24, Color.white);
            Text(82, 313, 960, 40, slot == null ? "セーブデータなし" :
                $"保存済み　{slot.date}　{SaveSummary(slot.progress)}", 22, Soft);
            Text(82, 378, 960, 40, saveMessage, 22, Gold);
            if (Action(48, 493, 315, 72, "ゲームに戻る", Soft))
            {
                mode = saveFrom;
                return;
            }
            if (!saved && Action(399, 493, 315, 72, slot == null ? "保存する" : "上書き保存", Mint)) WriteSlot();
            if (saved && Action(750, 493, 322, 72, "タイトルへ", Gold)) EnterTitle();
        }

        private static string SaveSummary(SeasonProgress data, string dayPrefix = "") => data.IsFinished
            ? $"エンディング　Lv.{data.Level}"
            : $"{Cups[data.Stage]}　{dayPrefix}{data.Day}日目　Lv.{data.Level}";

        private void WriteSlot()
        {
            var data = new SaveData
            {
                version = 1, date = DateTime.Now.ToString("yyyy/MM/dd HH:mm"),
                screen = saveFrom, progress = progress,
                stepsExplained = this.stepsExplained,
                smashExplained = this.smashExplained,
                rallyExplained = this.rallyExplained,
                returning = this.returning,
                lob = this.lob,
                finalLost = saveFrom == ScreenMode.Ending && !finalWon,
                attempts = this.attempts,
                successes = this.successes,
                playerScore = this.playerScore,
                opponentScore = this.opponentScore,
                tier = this.tier,
                speed = this.speed,
                time = this.time,
                duration = this.duration,
                between = this.between,
                nextDelay = this.nextDelay,
                feet = this.feet,
                landing = this.landing,
                rival = this.rival,
                launch = this.launch,
                notice = this.notice,
                pointNotice = this.pointNotice,
            };
            try
            {
                PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
                PlayerPrefs.Save();
                slot = ReadSlot();
                saved = slot != null;
                saveMessage = saved ? "保存しました。" : "保存を確認できませんでした。";
            }
            catch (PlayerPrefsException) { saveMessage = "保存できませんでした。端末の空き容量を確認してください。"; }
        }

        private void RestoreSlot()
        {
            var data = slot;
            progress = data.progress;
            mode = data.screen;
            stepsExplained = data.stepsExplained;
            smashExplained = data.smashExplained;
            rallyExplained = data.rallyExplained;
            returning = data.returning;
            lob = data.lob;
            attempts = data.attempts;
            successes = data.successes;
            playerScore = data.playerScore;
            opponentScore = data.opponentScore;
            tier = data.tier;
            speed = data.speed;
            time = data.time;
            duration = data.duration;
            between = data.between;
            nextDelay = data.nextDelay;
            feet = data.feet;
            landing = data.landing;
            rival = data.rival;
            launch = data.launch;
            notice = data.notice;
            pointNotice = data.pointNotice;
            stickId = -1;
            stick = Vector2.zero;
            overlay = OnCourt ? Overlay.Pause : Overlay.None;
            if (mode == ScreenMode.Ending)
            {
                finalWon = !data.finalLost;
                EnterEnding();
            }
        }
    }
}
