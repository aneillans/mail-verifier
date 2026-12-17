using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MailVerifier.Web.Models;

public class VerificationResult
{
    public int Id { get; set; }

    public int JobId { get; set; }

    public VerificationJob Job { get; set; } = null!;

    [Required]
    public string EmailAddress { get; set; } = string.Empty;

    public bool DomainExists { get; set; }

    public bool HasMxRecords { get; set; }

    public bool MailboxExists { get; set; }

    // Original test results (if this is a retest)
    public bool? OriginalDomainExists { get; set; }

    public bool? OriginalHasMxRecords { get; set; }

    public bool? OriginalMailboxExists { get; set; }

    public string SmtpLog { get; set; } = string.Empty;

    public string? ErrorMessage { get; set; }

    public DateTime VerifiedAt { get; set; } = DateTime.UtcNow;

    // Track first test date and whether this has been retested
    public DateTime? FirstTestedAt { get; set; }

    public bool IsRetested { get; set; } = false;

    public bool IsPotentialSoftFailure { get; set; }

    public string? SoftFailureNote { get; set; }

    /// <summary>The recipient domain accepted a random probe address, so RCPT acceptance proves nothing.</summary>
    public bool IsCatchAll { get; set; }

    /// <summary>Queued for re-verification by "Rerun"; cleared once the new result is stored.</summary>
    public bool PendingRetest { get; set; }

    [NotMapped]
    public bool IsRetryable =>
        !string.IsNullOrWhiteSpace(ErrorMessage) &&
        ErrorMessage.StartsWith("Temporary SMTP response", StringComparison.OrdinalIgnoreCase);

    [NotMapped]
    public bool IsVerified =>
        DomainExists && HasMxRecords && MailboxExists && string.IsNullOrWhiteSpace(ErrorMessage);

    /// <summary>The local part is exactly a role mailbox name (abuse, info, postmaster, ...).</summary>
    [NotMapped]
    public bool IsCommonMailbox => AtRiskRules.IsRoleMailbox(EmailAddress);

    /// <summary>Why the address itself is risky (never-send domain, trap or role name, test address,
    /// keyboard mash), regardless of the SMTP result.</summary>
    [NotMapped]
    public IReadOnlyList<string> AddressRiskReasons => AtRiskRules.GetAddressReasons(EmailAddress);

    /// <summary>Every reason this result is flagged, for display. Address reasons are listed even when the
    /// mailbox didn't verify; they only make the result "at risk" when it did.</summary>
    [NotMapped]
    public IReadOnlyList<string> AtRiskReasons
    {
        get
        {
            var reasons = new List<string>();
            if (IsPotentialSoftFailure)
                reasons.Add(string.IsNullOrWhiteSpace(SoftFailureNote) ? "Soft-failure list match" : $"Soft-failure list match: {SoftFailureNote}");
            if (IsCatchAll)
                reasons.Add("Catch-all domain");
            reasons.AddRange(AddressRiskReasons);
            return reasons;
        }
    }

    [NotMapped]
    public bool IsAtRisk => (IsVerified && (IsCatchAll || AddressRiskReasons.Count > 0)) || IsPotentialSoftFailure;

    [NotMapped]
    public bool IsInvalidMailbox =>
        DomainExists && HasMxRecords && !MailboxExists && string.IsNullOrWhiteSpace(ErrorMessage);
}
