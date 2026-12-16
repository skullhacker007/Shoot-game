namespace Conquerror.Interaction
{
    public interface IInteractionInput
    {
        bool InteractPressed { get; }
        bool InteractHeld { get; }
        string InteractLabel { get; }
    }
}
