namespace Shadows.Core.Dimensions;

/// <summary>
/// The settings of the world, in the order they are written in a combination. Turning one moves you to the
/// dimension next door. In another order, every combination would lead somewhere else.
///
/// Each is a circle. The town's end of it is at the top, and the darkness's is half way round. The two ways down differ,
/// so that both are worth taking.
/// </summary>
public enum Dial
{
    /// <summary>A whole day: noon, down through sunset to where there is no light at all, and up again through dawn.</summary>
    Light,
    /// <summary>Clear air, then on one side islands that float in it, and on the other haze.</summary>
    Air,
    /// <summary>The colour of everything that covers the ground, from green round to ash.</summary>
    Grass,
    /// <summary>Oak, pine, bare, fungal, crystal, and oak again.</summary>
    Trees,
    /// <summary>Open plain to dense forest.</summary>
    Growth,
    /// <summary>Flat land to mountains.</summary>
    Hills,
    /// <summary>Smooth ground to broken cliffs and overhangs.</summary>
    Crags,
    /// <summary>Solid rock to a honeycomb.</summary>
    Caves,
    /// <summary>Desert to drowned valleys.</summary>
    Water,
    /// <summary>Bare rock to deep earth.</summary>
    Soil,
    /// <summary>The kind of rock below.</summary>
    Stone,
    /// <summary>Common metals by the town, and rare ones by the darkness.</summary>
    Ore,
}
