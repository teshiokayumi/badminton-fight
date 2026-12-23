using UnityEngine;
using UnityEngine.Video;

namespace BadmintonFight
{
    public sealed partial class BadmintonSeason
    {
        private const float MovieStallLimit = 8;
        private VideoPlayer watchedMovie;
        private long watchedFrame;
        private float movieStall;

        // Movies freeze while the window is in the background and resume afterwards,
        // so only time spent in front without a new frame counts as a failure.
        private void WatchMovie()
        {
            VideoPlayer movie = mode == ScreenMode.Intro ? intro :
                mode == ScreenMode.Title && !titleReady ? titlePlayer :
                mode == ScreenMode.Ending && !endingReady ? endingPlayer : null;
            if (movie == null || movie != watchedMovie || movie.frame != watchedFrame)
            {
                watchedMovie = movie;
                watchedFrame = movie != null ? movie.frame : -1;
                movieStall = 0;
                return;
            }
            // The end-of-movie event can be missed, so resting on the last frame also counts as the end.
            bool atEnd = movie.frameCount > 0 && movie.frame >= (long)movie.frameCount - 1;
            if (!atEnd && !InFront) return;
            movieStall += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (movieStall < (atEnd ? 0.5f : MovieStallLimit)) return;
            if (!atEnd) Debug.LogWarning($"Movie stalled and was skipped: {movie.clip}");
            movieStall = 0;
            if (movie == intro) FinishIntro(movie);
            else if (movie == titlePlayer) EndTitleMovie(movie);
            else EndEndingMovie(movie);
        }

        private static bool InFront
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditorInternal.InternalEditorUtility.isApplicationActive;
#else
                return Application.isFocused;
#endif
            }
        }
    }
}
