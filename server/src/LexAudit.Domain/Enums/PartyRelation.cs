namespace LexAudit.Domain.Enums;

/// <summary>Who deals with whom. The law protects a consumer or an employee where it leaves two businesses to their bargain.</summary>
public enum PartyRelation
{
    Unknown = 0,
    Business = 1,
    Consumer = 2,
    Private = 3,
    /// <summary>Follows from the role of employer or employee.</summary>
    Employment = 4
}
