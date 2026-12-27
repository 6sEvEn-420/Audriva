namespace Audriva;

/// <summary>A paired Bluetooth device Windows exposes as an audio playback source.</summary>
internal sealed record BluetoothSource(string Id, string Name)
{
    public override string ToString() => Name;
}
