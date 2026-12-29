using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
namespace OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;

public sealed class HomepageAudienceRestriction : Entity<Guid>
{
    private HomepageAudienceRestriction()
    {
    }

    private HomepageAudienceRestriction(Guid id, Guid sectionId, HomepageAudienceKind kind, Guid audienceId)
        : base(id)
    {
        SectionId = sectionId;
        Kind = kind;
        AudienceId = audienceId;
    }

    public Guid SectionId { get; private set; }
    public HomepageAudienceKind Kind { get; private set; }
    public Guid AudienceId { get; private set; }

    public HomepageSection Section { get; private set; } = null!;

    public static HomepageAudienceRestriction Create(Guid sectionId, HomepageAudienceKind kind, Guid audienceId)
    {
        return new HomepageAudienceRestriction(Guid.NewGuid(), sectionId, kind, audienceId);
    }
}
