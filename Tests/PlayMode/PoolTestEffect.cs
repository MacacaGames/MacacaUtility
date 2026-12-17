namespace MacacaGames.Tests
{
    public sealed class PoolTestEffect : PoolableVfx
    {
        private bool playing;
        protected override void PlayVfx() => playing = true;
        protected override void StopVfx() => playing = false;
        public override bool IsVfxPlaying() => playing;
        // Keep playing until the test returns the effect explicitly.
        protected override void Update() { }
    }
}
