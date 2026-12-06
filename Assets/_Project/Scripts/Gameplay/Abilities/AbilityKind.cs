/// Magic or tech. The two halves pay for themselves differently, which is the
/// whole of the distinction at this level: magic spends essence every time it
/// is used and may reserve more while it runs, tech costs nothing to use but
/// reserves essence for as long as it is merely carried.
///
/// Worth keeping as data even though nothing branches on it yet. The buy menu
/// shows two columns, and the abilities that suppress magic without touching
/// tech need to know which is which.
public enum AbilityKind
{
    Magic,
    Tech,
}
