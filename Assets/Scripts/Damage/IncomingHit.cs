// A hit about to land on a ship (Ship.OnHitLanding). Whoever hears of it may block it whole. Check Blocked first: one
// block is enough, so the others stay ready for the next hit.
public class IncomingHit
{
    public Attack Attack { get; }
    public bool Blocked { get; private set; }

    public IncomingHit(Attack attack) => Attack = attack;

    public void Block() => Blocked = true;
}
