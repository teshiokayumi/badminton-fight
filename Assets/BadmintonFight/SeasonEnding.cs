using UnityEngine;
using UnityEngine.Video;

namespace BadmintonFight
{
    public sealed partial class BadmintonSeason
    {
        private VideoPlayer endingPlayer;
        private VideoClip victoryClip, defeatClip;
        private Texture2D victoryStill, defeatStill, winCut, defeatCut;
        private float endingDeadline;
        private bool endingReady;

        private void SetupEnding()
        {
            const string path = "BadmintonFight/Season/";
            victoryClip = Resources.Load<VideoClip>(path + "ending_victory");
            defeatClip = Resources.Load<VideoClip>(path + "ending_defeat");
            victoryStill = Resources.Load<Texture2D>(path + "ending_victory_still");
            defeatStill = Resources.Load<Texture2D>(path + "ending_defeat_still");
            winCut = Resources.Load<Texture2D>(path + "win");
            defeatCut = Resources.Load<Texture2D>(path + "def");
            endingPlayer = gameObject.AddComponent<VideoPlayer>();
            endingPlayer.playOnAwake = false;
            endingPlayer.renderMode = VideoRenderMode.APIOnly;
            endingPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            endingPlayer.loopPointReached += EndEndingMovie;
            endingPlayer.errorReceived += EndingError;
        }

        private void EnterEnding()
        {
            mode = ScreenMode.Ending;
            endingPlayer.clip = finalWon ? victoryClip : defeatClip;
            endingReady = !endingPlayer.clip;
            if (endingReady) return;
            endingDeadline = Time.unscaledTime + (float)endingPlayer.clip.length + 8;
            endingPlayer.Play();
        }

        private void EndingError(VideoPlayer player, string message)
        {
            Debug.LogWarning(message);
            EndEndingMovie(player);
        }

        private void EndEndingMovie(VideoPlayer player)
        {
            endingReady = true;
            player.Stop();
        }

        private void DrawEnding()
        {
            if (!endingReady && Time.unscaledTime > endingDeadline) EndEndingMovie(endingPlayer);
            DrawPicture(!endingReady ? endingPlayer.texture : finalWon ? victoryStill : defeatStill);
            if (!endingReady)
            {
                if (Action(912, 560, 176, 58, "スキップ", Soft)) EndEndingMovie(endingPlayer);
                return;
            }
            if (finalWon)
            {
                if (Action(96, 541, 292, 70, "セーブ", Mint)) OpenSave();
                if (Action(732, 541, 292, 70, "はじめに戻る", Gold)) EnterTitle();
            }
            else
            {
                if (Action(96, 541, 292, 70, "はじめから", Gold)) ResetSeason();
                if (Action(732, 541, 292, 70, "セーブ", Mint)) OpenSave();
            }
        }

        // Shown between the result of every cup except the last one and the next season.
        private void DrawCupPicture()
        {
            DrawPicture(playerScore == 5 ? winCut : defeatCut);
            if (Action(912, 560, 176, 58, "次へ", Mint)) NextSeason();
        }

        private static void DrawPicture(Texture picture)
        {
            if (picture != null)
                GUI.DrawTexture(new Rect(0, 0, 1120, 640), picture, ScaleMode.ScaleToFit);
        }
    }
}
