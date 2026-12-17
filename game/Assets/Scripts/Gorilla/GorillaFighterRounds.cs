namespace Bubba.Gorilla
{
    /// Best of three: the fighter who was knocked out last round gets up off the mat into the stance.
    public partial class GorillaFighter
    {
        public void StandUp()
        {
            if (IsKO || anim == null || moves.getUp == null || !anim.Has(moves.getUp.clip)) return;
            Begin(moves.getUp, aim: false);
        }
    }
}
