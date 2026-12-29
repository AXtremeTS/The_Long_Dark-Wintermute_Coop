using System;
using MelonLoader;
[assembly:MelonInfo(typeof(Probe),"Wintermute compatibility probe","0.1.0","WintermuteCoop")]
public sealed class Probe:MelonMod {
    public override void OnInitializeMelon() {
        LoggerInstance.Msg("Story interop generated. Stopping before the game opens any campaign.");
        Environment.Exit(0);
    }
}
