namespace EvidencePortal.Api.Services.Ai;

public class OpenAiOptions
{
    public const string Section = "OpenAI";

    public bool Enabled { get; set; } = true;
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gpt-4o-mini";
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
    public int TimeoutSeconds { get; set; } = 90;
    public int MaxTextChars { get; set; } = 20000;
    public int MaxAttachmentSizeMb { get; set; } = 10;
    public bool SendFiles { get; set; } = true;

    public bool IsConfigured =>
        Enabled && !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Model);
}
