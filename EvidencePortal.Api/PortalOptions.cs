namespace EvidencePortal.Api;

public class PortalOptions
{
    public int ExpiringSoonDays { get; set; } = 30;

    public string UploadsFolder { get; set; } = "uploads";

    public int MaxFileSizeMb { get; set; } = 25;

    public string ObligationsJsonPath { get; set; } = "Data/obveze.json";

    public string FrontendFolder { get; set; } = "../frontend";

    public string[] CorsOrigins { get; set; } = [];

    public int SessionHours { get; set; } = 8;
}
