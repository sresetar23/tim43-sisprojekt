namespace EvidencePortal.Api.Models;

public class Company
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Oib { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public List<Evidence> Evidence { get; set; } = [];
}

public class Category
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public List<Obligation> Obligations { get; set; } = [];
}

public class Obligation
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Source { get; set; } = "";
    public int ReviewIntervalMonths { get; set; } = 12;
    public List<EvidenceSuggestion> EvidenceSuggestions { get; set; } = [];
    public List<Evidence> Evidence { get; set; } = [];
}

public class EvidenceSuggestion
{
    public int Id { get; set; }
    public int ObligationId { get; set; }
    public Obligation Obligation { get; set; } = null!;
    public string Text { get; set; } = "";
    public int SortOrder { get; set; }
}

public enum InputMode
{
    File,
    Text,
    Url,
    FileOrText,
}

public class EvidenceType
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public InputMode InputMode { get; set; }
    public string AllowedExtensions { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Evidence
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public int ObligationId { get; set; }
    public Obligation Obligation { get; set; } = null!;
    public int EvidenceTypeId { get; set; }
    public EvidenceType EvidenceType { get; set; } = null!;

    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string ResponsiblePerson { get; set; } = "";

    public DateOnly Date { get; set; }
    public DateTime CreatedUtc { get; set; }

    public string? Text { get; set; }
    public string? Url { get; set; }
    public string? FileOriginalName { get; set; }
    public string? FileStoredName { get; set; }
    public string? FileContentType { get; set; }
    public long? FileSize { get; set; }

    public AiAnalysis? AiAnalysis { get; set; }
}

public enum Coverage
{
    Full,
    Partial,
    None,
}

public enum AiStatus
{
    Success,
    Error,
}

public enum AiVerdict
{
    Confirmed,
    Partial,
    Mismatch,
    Undetermined,
}

public class AiAnalysis
{
    public int Id { get; set; }
    public int EvidenceId { get; set; }
    public Evidence Evidence { get; set; } = null!;

    public AiStatus Status { get; set; }
    public string? Model { get; set; }

    public int? SuggestedObligationId { get; set; }
    public string? SuggestedObligationCode { get; set; }
    public string? SuggestedObligationName { get; set; }
    public Coverage? SuggestedCoverage { get; set; }

    public Coverage? SelectedCoverage { get; set; }
    public string? SelectedReasoning { get; set; }

    public int? Confidence { get; set; }
    public string? Reasoning { get; set; }

    public bool ContentRead { get; set; }
    public string? ContentNote { get; set; }

    public string RelevantJson { get; set; } = "[]";

    public string? Error { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public enum EvidenceStatus
{
    Valid = 0,
    ExpiringSoon = 1,
    Expired = 2,
    Missing = 3,
}
