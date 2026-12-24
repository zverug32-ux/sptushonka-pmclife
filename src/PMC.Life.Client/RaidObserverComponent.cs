using System;
using UnityEngine;

namespace PMC.Life.Client;

public sealed class RaidObserverComponent : MonoBehaviour
{
    public RaidObserverComponent(IntPtr pointer) : base(pointer) { }
    private void Update() => RaidActivity.Tick();
    private void OnDestroy() => RaidActivity.End();
}
