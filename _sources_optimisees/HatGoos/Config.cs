namespace HatGoos
{
    internal class Config
    {
        public enum HatType
        {
            Default,
            None,
            Custom
        }

        public HatType HatMode { get; set; } = HatType.Default;

        public float HorizontalSize { get; set; } = 1.5f;

        public float HatPosition { get; set; } = 0.6f;

        public string CustomHatPath { get; set; } = "";
    }
}
