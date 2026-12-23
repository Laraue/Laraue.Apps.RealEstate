namespace Laraue.Apps.RealEstate.Contracts;

/// <summary>
/// Facts that an advertisement states: all but <see cref="DeveloperListing"/> come from its text, which a model reads.
/// The values are bits of one number in the database,
/// so a number is never reused: a tag that is dropped leaves a gap.
/// </summary>
[Flags]
public enum DescriptionTags : long
{
    None = 0,

    /// <summary>The seller says the flat is not built yet or not handed over.</summary>
    NotBuiltYet = 1 << 0,

    /// <summary>The price is paid in parts, an installment plan is offered.</summary>
    InstallmentPlan = 1 << 1,

    /// <summary>Parking, storage or another extra is sold for a price on top of the listed one.</summary>
    ExtrasPricedSeparately = 1 << 2,

    /// <summary>The seller is in a hurry to sell.</summary>
    UrgentSale = 1 << 3,

    /// <summary>The seller says that there is no agency, the flat is sold by the owner.</summary>
    OwnerDirect = 1 << 4,

    /// <summary>The flat is rented out now.</summary>
    RentedOut = 1 << 5,

    /// <summary>The furniture is a part of the sale.</summary>
    FurnitureIncluded = 1 << 6,

    /// <summary>What is sold is not a flat: a shop, an office, a garage, a whole house or land.</summary>
    NotAFlat = 1 << 7,

    /// <summary>A large part of the listed area is not living space: a yard, a terrace, an attic or a basement.</summary>
    AreaNotAllLiving = 1 << 8,

    /// <summary>The text says nothing about the flat itself, or there is no text.</summary>
    NoFlatInfo = 1 << 9,

    /// <summary>
    /// A developer advertises a project, not one finished flat, so the photos may be renderings. Set by a rule from the
    /// fields of the advertisement, the model does not know this tag.
    /// </summary>
    DeveloperListing = 1 << 10,
}
