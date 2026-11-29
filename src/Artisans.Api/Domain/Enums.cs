namespace Artisans.Api.Domain;

public enum UserRole
{
    Customer = 0,
    Artisan = 1,
    Admin = 2
}

/// <summary>Lifecycle of an artisan profile (SR-8).</summary>
public enum VerificationStatus
{
    Unverified = 0, // profile created, no ID submitted yet
    Pending = 1,    // ID submitted, waiting on admin
    Approved = 2,   // admin approved; eligible for search + Verified badge
    Rejected = 3,   // admin rejected, with a reason
    Suspended = 4   // taken down by admin
}

public enum ContactType
{
    Call = 0,
    WhatsApp = 1
}

public enum ReportTargetType
{
    Artisan = 0,
    Review = 1
}

public enum ReportStatus
{
    Open = 0,
    Resolved = 1
}
