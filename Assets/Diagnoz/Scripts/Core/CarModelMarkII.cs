using System.Collections.Generic;
using UnityEngine;

namespace CarDiagnosis.Core
{
    public enum HingeOpen { Up, Outward }

    // Шарнир по assembly_nodes.md. Pivot — в метрах glTF (+Y вверх, -Z вперёд, +X вправо).
    // Знак угла в Unity выбирает Editor-скрипт по направлению движения (вверх / наружу),
    // потому что при импорте FBX ось X может отразиться.
    public sealed class HingeSpec
    {
        public readonly string Node, Label;
        public readonly Vector3 Pivot;
        public readonly bool Vertical;      // true — дверь (ось вверх), false — капот и багажник (поперечная ось)
        public readonly float Angle;        // модуль угла открытия, градусы
        public readonly HingeOpen Expect;
        public HingeSpec(string node, string label, Vector3 pivot, bool vertical, float angle, HingeOpen expect)
        { Node = node; Label = label; Pivot = pivot; Vertical = vertical; Angle = angle; Expect = expect; }
    }

    // Узлы модели Toyota Mark II X100 из assembly_nodes.md (135 узлов, 119 мешей). Порядок: имя, родитель.
    public static class CarModelMarkII
    {
        public const string Root = "Car";
        public const string ServiceWheelHolder = "ServiceWheel_FL";   // создаёт Editor-скрипт
        public const string GeneratedWinterTire = "Tire_FL_Winter";   // если художник не сделал свою — копия Tire_FL

        private static readonly string[] Pairs =
        {
            "Car", "", "Body", "Car", "Body_Shell", "Body", "Glass_Windshield", "Body",
            "Glass_Rear", "Body", "Glass_Quarter_L", "Body", "Glass_Quarter_R", "Body", "Bumper_Front", "Body",
            "Bumper_Rear", "Body", "Grille", "Body", "Headlight_L", "Body", "Headlight_R", "Body",
            "Taillight_L", "Body", "Taillight_R", "Body", "Hood", "Car", "Trunk_Lid", "Car",
            "Taillight_Inner_L", "Trunk_Lid", "Taillight_Inner_R", "Trunk_Lid", "Trunk_Garnish", "Trunk_Lid", "Door_FL", "Car",
            "Glass_Door_FL", "Door_FL", "Mirror_L", "Door_FL", "Door_FR", "Car", "Glass_Door_FR", "Door_FR",
            "Mirror_R", "Door_FR", "Door_RL", "Car", "Glass_Door_RL", "Door_RL", "Door_RR", "Car",
            "Glass_Door_RR", "Door_RR", "Wheel_FL", "Car", "WheelSpin_FL", "Wheel_FL", "Tire_FL", "WheelSpin_FL",
            "Wheel_Rim_FL", "WheelSpin_FL", "Brake_Disc_FL", "WheelSpin_FL", "Hub_FL", "WheelSpin_FL", "Caliper_FL", "Wheel_FL",
            "Wheel_FR", "Car", "WheelSpin_FR", "Wheel_FR", "Tire_FR", "WheelSpin_FR", "Wheel_Rim_FR", "WheelSpin_FR",
            "Brake_Disc_FR", "WheelSpin_FR", "Hub_FR", "WheelSpin_FR", "Caliper_FR", "Wheel_FR", "Wheel_RL", "Car",
            "WheelSpin_RL", "Wheel_RL", "Tire_RL", "WheelSpin_RL", "Wheel_Rim_RL", "WheelSpin_RL", "Brake_Disc_RL", "WheelSpin_RL",
            "Hub_RL", "WheelSpin_RL", "Caliper_RL", "Wheel_RL", "Wheel_RR", "Car", "WheelSpin_RR", "Wheel_RR",
            "Tire_RR", "WheelSpin_RR", "Wheel_Rim_RR", "WheelSpin_RR", "Brake_Disc_RR", "WheelSpin_RR", "Hub_RR", "WheelSpin_RR",
            "Caliper_RR", "Wheel_RR", "Engine", "Car", "AC_Compressor", "Engine", "Air_Filter_Box", "Engine",
            "Alternator", "Engine", "Battery", "Engine", "Battery_TerminalMinus", "Engine", "Battery_TerminalPlus", "Engine",
            "Battery_Tray", "Engine", "Belt", "Engine", "Brake_Booster", "Engine", "Brake_Fluid_Reservoir", "Engine",
            "CoilPack", "Engine", "Cooling_Fan", "Engine", "Crankshaft_Pulley", "Engine", "Cylinder_Head", "Engine",
            "Engine_Block", "Engine", "Engine_Mount_L", "Engine", "Engine_Mount_R", "Engine", "Exhaust_Manifold", "Engine",
            "Expansion_Tank", "Engine", "Fan_Shroud", "Engine", "Fuse_Box", "Engine", "Intake_Manifold", "Engine",
            "Intake_Pipe", "Engine", "Master_Cylinder", "Engine", "Oil_Pan", "Engine", "PowerSteering_Pump", "Engine",
            "PowerSteering_Reservoir", "Engine", "Radiator", "Engine", "Radiator_Hose_Lower", "Engine", "Radiator_Hose_Upper", "Engine",
            "Starter", "Engine", "Throttle_Body", "Engine", "Valve_Cover", "Engine", "Washer_Fluid_Tank", "Engine",
            "Drivetrain", "Car", "Gearbox", "Drivetrain", "Driveshaft", "Drivetrain", "Rear_Differential", "Drivetrain",
            "Axle_Shaft_L", "Drivetrain", "Axle_Shaft_R", "Drivetrain", "Suspension", "Car", "Control_Arm_FL_Lower", "Suspension",
            "Control_Arm_FL_Upper", "Suspension", "Control_Arm_FR_Lower", "Suspension", "Control_Arm_FR_Upper", "Suspension", "Knuckle_FL", "Suspension",
            "Knuckle_FR", "Suspension", "Rear_Suspension_Arms_L", "Suspension", "Rear_Suspension_Arms_R", "Suspension", "Shock_FL", "Suspension",
            "Shock_FR", "Suspension", "Shock_RL", "Suspension", "Shock_RR", "Suspension", "Spring_FL", "Suspension",
            "Spring_FR", "Suspension", "Spring_RL", "Suspension", "Spring_RR", "Suspension", "Stabilizer_Front", "Suspension",
            "Steering_Column", "Suspension", "Steering_Rack", "Suspension", "Subframe_Front", "Suspension", "Tie_Rod_L", "Suspension",
            "Tie_Rod_R", "Suspension", "Exhaust", "Car", "Exhaust_Front_Pipe", "Exhaust", "Catalytic_Converter", "Exhaust",
            "Muffler_Mid", "Exhaust", "Muffler_Rear", "Exhaust", "FuelTank", "Car", "Fuel_Tank", "FuelTank",
            "Interior", "Car", "Dashboard", "Interior", "SteeringWheel", "Interior", "Seat_FL", "Interior",
            "Seat_FR", "Interior", "Seat_RearBench", "Interior", "Floor_Console", "Interior",
        };

        private static string[] names;
        private static Dictionary<string, string> parents;

        public static IReadOnlyList<string> Nodes { get { Build(); return names; } }
        public static string ParentOf(string node) { Build(); return parents.TryGetValue(node ?? "", out string p) ? p : null; }
        public static bool Has(string node) { Build(); return node != null && parents.ContainsKey(node); }
        // Имя, которое может появиться в собранном префабе, хотя его нет в FBX.
        public static bool IsGenerated(string node) => node == GeneratedWinterTire || node == ServiceWheelHolder;

        private static void Build()
        {
            if (names != null) return;
            var n = new string[Pairs.Length / 2];
            var p = new Dictionary<string, string>();
            for (int i = 0; i < n.Length; i++) { n[i] = Pairs[2 * i]; p[n[i]] = Pairs[2 * i + 1]; }
            names = n; parents = p;
        }

        public static readonly HingeSpec[] Hinges =
        {
            new HingeSpec("Hood", "капот", new Vector3(0f, .978f, -.78f), false, 60f, HingeOpen.Up),
            new HingeSpec("Trunk_Lid", "багажник", new Vector3(0f, 1f, 1.6f), false, 65f, HingeOpen.Up),
            new HingeSpec("Door_FL", "передняя левая дверь", new Vector3(-.862f, .63f, -.765f), true, 65f, HingeOpen.Outward),
            new HingeSpec("Door_FR", "передняя правая дверь", new Vector3(.862f, .63f, -.765f), true, 65f, HingeOpen.Outward),
            new HingeSpec("Door_RL", "задняя левая дверь", new Vector3(-.88f, .63f, .336f), true, 65f, HingeOpen.Outward),
            new HingeSpec("Door_RR", "задняя правая дверь", new Vector3(.88f, .63f, .336f), true, 65f, HingeOpen.Outward),
        };

        // Pivot колёс (для проверки импорта), метры glTF.
        public static readonly KeyValuePair<string, Vector3>[] WheelPivots =
        {
            new KeyValuePair<string, Vector3>("Wheel_FL", new Vector3(-.7425f, .3173f, -1.365f)),
            new KeyValuePair<string, Vector3>("Wheel_FR", new Vector3(.7425f, .3173f, -1.365f)),
            new KeyValuePair<string, Vector3>("Wheel_RL", new Vector3(-.7475f, .3173f, 1.365f)),
            new KeyValuePair<string, Vector3>("Wheel_RR", new Vector3(.7475f, .3173f, 1.365f)),
        };

        // Группы, у мелких деталей которых тени не нужны (под машиной и в салоне их не видно).
        public static readonly string[] NoShadowGroups = { "Suspension", "Drivetrain", "Exhaust", "FuelTank", "Interior" };
    }
}
