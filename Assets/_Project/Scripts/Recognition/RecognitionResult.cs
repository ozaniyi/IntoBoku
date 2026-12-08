namespace Game.Recognition
{
    /// <summary>
    /// Immutable output of a point-cloud gesture recognition query.
    /// </summary>
    public readonly struct RecognitionResult
    {
        public static readonly RecognitionResult None = new RecognitionResult(string.Empty, 0f, false);

        public string TemplateName { get; }
        public float Score { get; }
        public bool IsMatch { get; }

        public RecognitionResult(string templateName, float score, bool isMatch)
        {
            TemplateName = templateName ?? string.Empty;
            Score = score;
            IsMatch = isMatch;
        }

        public override string ToString() => $"{TemplateName} (Score: {Score:F2}, Match: {IsMatch})";
    }
}
