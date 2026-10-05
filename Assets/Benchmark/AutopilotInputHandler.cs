using Unity.FPS.Gameplay;
using UnityEngine;

namespace Benchmark
{
    /// <summary>
    /// Subclasa PlayerInputHandler care intoarce valori scriptate in loc sa citeasca Input real.
    /// Folosita doar in modul -benchmark; Autopilot.cs seteaza campurile publice in fiecare cadru,
    /// inainte ca PlayerCharacterController.Update() sa le citeasca (vezi [DefaultExecutionOrder] pe Autopilot).
    /// </summary>
    public class AutopilotInputHandler : PlayerInputHandler
    {
        public Vector3 ScriptedMove;
        public float ScriptedLookHorizontal;
        public float ScriptedLookVertical;
        public bool ScriptedFireHeld;
        public bool ScriptedJumpDown;
        public bool ScriptedSprintHeld;

        public override bool CanProcessInput() => true;
        public override Vector3 GetMoveInput() => ScriptedMove;
        public override float GetLookInputsHorizontal() => ScriptedLookHorizontal;
        public override float GetLookInputsVertical() => ScriptedLookVertical;
        public override bool GetJumpInputDown() => ScriptedJumpDown;
        public override bool GetJumpInputHeld() => ScriptedJumpDown;
        public override bool GetFireInputHeld() => ScriptedFireHeld;
        public override bool GetAimInputHeld() => false;
        public override bool GetSprintInputHeld() => ScriptedSprintHeld;
        public override bool GetCrouchInputDown() => false;
        public override bool GetCrouchInputReleased() => false;
        public override bool GetReloadButtonDown() => false;
        public override int GetSwitchWeaponInput() => 0;
        public override int GetSelectWeaponInput() => 0;
    }
}
