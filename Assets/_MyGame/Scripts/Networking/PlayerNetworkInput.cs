using Fusion;
using UnityEngine;

public struct PlayerNetworkInput : INetworkInput
{
    public Vector2 Move;
    public NetworkBool CrouchPressed;
    public NetworkBool AbilityPressed;
    public NetworkBool InteractPressed;
    public NetworkBool HealPressed;
}
