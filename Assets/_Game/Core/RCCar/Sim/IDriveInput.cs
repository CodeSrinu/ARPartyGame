namespace ARParty.RCCar.Sim
{
    /// <summary>Supplies the latest driver intent for a simulation tick.</summary>
    public interface IDriveInput
    {
        DriveCommand Sample(uint tick);
    }
}
