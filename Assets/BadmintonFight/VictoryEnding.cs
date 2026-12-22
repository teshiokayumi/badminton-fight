using UnityEngine;
using UnityEngine.Video;

namespace BadmintonFight
{
    public sealed partial class BadmintonSeason
    {
        private VideoPlayer endingPlayer;
        private Texture2D endingStill;
        private float endingDeadline;
        private bool endingReady;

        private void SetupEnding()
        {
            endingStill = Resources.Load<Texture2D>("BadmintonFight/Season/EndingStill");
            endingPlayer = gameObject.AddComponent<VideoPlayer>();
            endingPlayer.playOnAwake = false;
            endingPlayer.renderMode = VideoRenderMode.APIOnly;
            endingPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            endingPlayer.clip = Resources.Load<VideoClip>("BadmintonFight/Season/ending_victory");
            endingPlayer.loopPointReached += EndVictoryMovie;
            endingPlayer.errorReceived += VictoryError;
        }

        private void EnterEnding()
        {
            mode = ScreenMode.Ending;
            if (!finalWon) return;
            endingReady = !endingPlayer.clip;
            if (endingReady) return;
            endingDeadline = Time.unscaledTime + (float)endingPlayer.clip.length + 8;
            endingPlayer.Play();
        }

        private void VictoryError(VideoPlayer player, string message)
        {
            Debug.LogWarning(message);
            EndVictoryMovie(player);
        }

        private void EndVictoryMovie(VideoPlayer player)
        {
            endingReady = true;
            player.Stop();
        }

        private void DrawVictory()
        {
            if (!endingReady && Time.unscaledTime > endingDeadline) EndVictoryMovie(endingPlayer);
            Texture frame = endingReady ? endingStill : endingPlayer.texture;
            if (frame != null)
                GUI.DrawTexture(new Rect(0, 0, 1120, 640), frame, ScaleMode.ScaleToFit);
            if (!endingReady)
            {
                if (Action(912, 560, 176, 58, "スキップ", Soft)) EndVictoryMovie(endingPlayer);
                return;
            }
            if (Action(96, 541, 292, 70, "セーブ", Mint)) OpenSave();
            if (Action(732, 541, 292, 70, "はじめに戻る", Gold)) EnterTitle();
        }
    }
}
