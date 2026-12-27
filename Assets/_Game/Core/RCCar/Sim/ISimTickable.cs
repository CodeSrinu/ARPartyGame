namespace ARParty.RCCar.Sim
{
    /// <summary>Receives one fixed simulation tick from <see cref="SimWorld"/>.</summary>
    public interface ISimTickable
    {
        void SimTick(uint tick, float dt);
    }
}
