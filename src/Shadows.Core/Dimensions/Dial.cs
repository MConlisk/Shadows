namespace Shadows.Core.Dimensions;

/// <summary>
/// The settings of the world, in the order they are written in a combination. Turning one moves you to the
/// dimension next door. In another order, every combination would lead somewhere else.
/// </summary>
public enum Dial
{
    /// <summary>Gold noon round to starlight.</summary>
    Light,
    /// <summary>Thick haze through clear air to islands that float in it.</summary>
    Air,
    /// <summary>The colour of everything that covers the ground.</summary>
    Grass,
    /// <summary>Oak, pine, bare, fungal, crystal.</summary>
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
    /// <summary>Common metals to rare ones.</summary>
    Ore,
}
