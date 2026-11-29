using System;
using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using Unity.Profiling;
using UnityEngine;

namespace Benchmark
{
    [Serializable]
    public class AutopilotWaypoint
    {
        public Transform Point;
        [Tooltip("Daca e bifat, jucatorul trage continuu cat timp se apropie de acest waypoint")]
        public bool FireWhileApproaching;
    }

    /// <summary>
    /// Scenariu determinist, bazat pe timp: jucatorul urmeaza un traseu fix de waypoint-uri prin
    /// zona cu cei mai multi inamici, cu viteza constanta, si trage in ferestre fixe de timp.
    /// Activ doar in modul -benchmark (acelasi flag care porneste PerfRecorder).
    /// Jucatorul e facut invulnerabil in acest mod (Health.Invincible), ca sa nu moara la mijlocul
    /// masuratorii; asta NU schimba nicio alta logica de gameplay.
    ///
    /// Varianta aleasa: "preferata" din cerinta - injecteaza input determinist in sistemul de input
    /// existent (AutopilotInputHandler : PlayerInputHandler), nu muta transform-ul direct. Astfel
    /// trec prin acelasi cod real de miscare/fizica/tragere ca un jucator uman, ceea ce face
    /// masuratorile de profilare reprezentative pentru joc.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class Autopilot : MonoBehaviour
    {
        [Tooltip("Traseul fix, in ordine, prin zona cea mai solicitanta a nivelului")]
        public List<AutopilotWaypoint> Waypoints = new List<AutopilotWaypoint>();

        [Tooltip("Viteza unghiulara maxima de rotatie (grade/secunda)")]
        public float TurnSpeedDegPerSec = 180f;

        [Tooltip("Raza la care se considera ca a ajuns la waypoint")]
        public float ArrivalRadius = 1.5f;

        [Tooltip("Daca traseul se termina inainte de durata totala a scenariului, reia de la inceput")]
        public bool LoopPath = true;

        // [Lab2] FIX: inainte se apela Environment.GetCommandLineArgs().Contains(...) la FIECARE cadru
        // (tablou nou de string-uri + enumerator LINQ = ~1,5 KB GC.Alloc/cadru). Acum se calculeaza o singura data.
        static readonly bool s_IsBenchmarkMode = Environment.GetCommandLineArgs().Contains("-benchmark");
        static bool IsBenchmarkMode => s_IsBenchmarkMode;

        AutopilotInputHandler m_Input;
        PlayerCharacterController m_Controller;
        Health m_Health;
        int m_CurrentWaypoint;

        void Awake()
        {
            if (!IsBenchmarkMode)
            {
                enabled = false;
                return;
            }

            SwapInputHandler();

            m_Controller = GetComponent<PlayerCharacterController>();
            m_Health = GetComponent<Health>();
            if (m_Health != null)
                m_Health.Invincible = true; // doar in -benchmark, documentat in scenariu_baseline.md
        }

        void SwapInputHandler()
        {
            var original = GetComponent<PlayerInputHandler>();
            if (original is AutopilotInputHandler)
            {
                m_Input = (AutopilotInputHandler)original;
                return;
            }

            // copiem valorile publice expuse (sensibilitate etc.) inainte de a inlocui componenta.
            // DestroyImmediate (nu Destroy) e necesar aici: trebuie ca GetComponent<PlayerInputHandler>()
            // apelat de alte scripturi (ex. Jetpack) in Start()-ul lor, in acelasi cadru, sa gaseasca
            // deja noua componenta si nu un obiect "zombie" care nu va mai apuca sa ruleze Start().
            string json = JsonUtility.ToJson(original);
            DestroyImmediate(original);

            m_Input = gameObject.AddComponent<AutopilotInputHandler>();
            JsonUtility.FromJsonOverwrite(json, m_Input);
        }

        // [Lab2] ProfilerMarker-e pentru a vedea separat in Profiler ce parte din Update aloca memorie
        static readonly ProfilerMarker s_ModeCheckMarker = new ProfilerMarker("Lab2.Autopilot.ModeCheck");
        static readonly ProfilerMarker s_SteerMarker = new ProfilerMarker("Lab2.Autopilot.Steer");

        void Update()
        {
            bool benchmark;
            using (s_ModeCheckMarker.Auto())
                benchmark = IsBenchmarkMode;
            if (!benchmark || m_Input == null || Waypoints.Count == 0)
                return;

            using (s_SteerMarker.Auto())
                Steer();
        }

        void Steer()
        {

            AutopilotWaypoint target = Waypoints[m_CurrentWaypoint];
            if (target?.Point == null)
            {
                AdvanceWaypoint();
                return;
            }

            Vector3 toTarget = target.Point.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;

            if (distance <= ArrivalRadius)
            {
                AdvanceWaypoint();
                return;
            }

            // --- rotatie (yaw) spre waypoint, exprimata ca input de look pentru PlayerCharacterController ---
            float desiredYaw = Quaternion.LookRotation(toTarget.normalized, Vector3.up).eulerAngles.y;
            float currentYaw = transform.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(currentYaw, desiredYaw);
            float maxYawThisFrame = TurnSpeedDegPerSec * Time.deltaTime;
            float yawStep = Mathf.Clamp(yawDelta, -maxYawThisFrame, maxYawThisFrame);

            float rotationSpeed = m_Controller != null ? m_Controller.RotationSpeed : 200f;
            float rotationMultiplier = m_Controller != null ? m_Controller.RotationMultiplier : 1f;
            m_Input.ScriptedLookHorizontal = rotationSpeed * rotationMultiplier > 0.0001f
                ? yawStep / (rotationSpeed * rotationMultiplier)
                : 0f;
            m_Input.ScriptedLookVertical = 0f;

            // --- miscare: inainte doar daca suntem rezonabil aliniati cu tinta ---
            bool facingTarget = Mathf.Abs(yawDelta) < 30f;
            Vector3 localMove = facingTarget ? new Vector3(0f, 0f, 1f) : Vector3.zero;
            m_Input.ScriptedMove = localMove;

            m_Input.ScriptedFireHeld = target.FireWhileApproaching;
            m_Input.ScriptedJumpDown = false;
            m_Input.ScriptedSprintHeld = false;
        }

        void AdvanceWaypoint()
        {
            m_CurrentWaypoint++;
            if (m_CurrentWaypoint >= Waypoints.Count)
            {
                m_CurrentWaypoint = LoopPath ? 0 : Waypoints.Count - 1;
            }
        }
    }
}
