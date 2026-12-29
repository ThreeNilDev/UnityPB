/// What the presentation layer should play for an ability. Data about the
/// ability, so it lives on the asset beside the costs; read only by
/// `AbilityEffects`, and by nothing in the simulation.
///
/// It exists so that `AbilityEffects` does not grow `is TeleportAbility`. The
/// whole point of `AbilityData` is that adding the other eleven abilities is a
/// subclass and an asset and nothing else, and a presentation component that
/// type-checked its way through them would quietly undo that: every new
/// ability would mean editing the effects too.
///
/// Deliberately a short closed list rather than a prefab reference per
/// ability. There are two abilities and two looks; a general effects system
/// is a thing to build when something actually needs one, not before.
public enum AbilityLook
{
    /// Nothing. The default, so an ability that has not thought about it
    /// draws nothing rather than drawing the wrong thing.
    None,

    /// You were there and now you are here: a streak along the way and a ring
    /// at each end. Teleport.
    Blink,

    /// Something is running and you are faster: a trail off the body for
    /// anyone watching, and the view opening up for the body itself.
    /// Wired Reflexes.
    Surge,
}
