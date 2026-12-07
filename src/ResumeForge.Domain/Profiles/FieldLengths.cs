namespace ResumeForge.Domain.Profiles;

/// <summary>
/// Maximum lengths shared by the domain rules, the database columns (EF configuration)
/// and the input forms, so the three can never disagree.
/// </summary>
public static class FieldLengths
{
    public const int Name = 100;
    public const int Title = 150;
    public const int Email = 256;
    public const int Phone = 30;
    public const int Location = 100;
    public const int Url = 300;
    public const int Summary = 2000;
    public const int Bullet = 300;
    public const int SkillName = 50;
    public const int SkillCategory = 50;
    public const int Issuer = 100;
    public const int ProjectDescription = 1000;
}
