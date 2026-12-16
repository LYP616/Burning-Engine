using UnityEngine;
using Package = CarController.PitPackage;

// Multipliers relative to an unmodified balanced chassis.
public struct CarBuildStats
{
    public float Speed, Grip, Acceleration, Mass, Steering, Impulse;
    public float BoostBonus, BoostDurationFactor;
    public bool Coil, Generator, Efficient, Quick;
    public float Service(float seconds) => Mathf.Max(.5f, seconds - (Quick ? 1f : 0f));

    public static CarBuildStats Calculate(RacingSeries.Chassis frame, Package pack,
        CarUpgradePart first, CarUpgradePart second, CarUpgradePart third)
    {
        var s=new CarBuildStats {Speed=1, Grip=1, Acceleration=1, Mass=1, Steering=1, Impulse=1};
        s.Add(first); s.Add(second); s.Add(third);
        bool light=frame==RacingSeries.Chassis.Lightweight, heavy=frame==RacingSeries.Chassis.Heavy;
        s.Mass=Mathf.Max(.01f,s.Mass)*(light?.8f:heavy?1.25f:1f);
        s.Steering=heavy?.95f:1;
        s.Acceleration=Mathf.Max(.01f,s.Acceleration)*(light?1.12f:heavy?.92f:1f)*(pack==Package.ArmoredShell?.92f:1f);
        s.Grip=Mathf.Clamp(s.Grip*(light?1.05f:1f)*(pack==Package.GripWheels?1.15f:1f),.01f,1.3f);
        s.Speed=Mathf.Clamp(s.Speed*(pack==Package.GripWheels?.95f:1f),.01f,1.35f);
        s.Impulse=Mathf.Clamp(s.Impulse*(pack==Package.ArmoredShell?.7f:1f),.5f,1f);
        s.BoostBonus=(pack==Package.SprintBattery?.40f:.30f)-(s.Efficient?.05f:0);
        s.BoostDurationFactor=(pack==Package.SprintBattery?.8f:1f)*(s.Efficient?1.25f:1f);
        return s;
    }

    private void Add(CarUpgradePart part)
    {
        if(!part)return;
        Speed+=part.topSpeedMultiplier-1; Grip+=part.gripMultiplier-1;
        Acceleration+=part.accelerationMultiplier-1; Mass+=part.massMultiplier-1;
        Impulse-=part.impulseReduction;
        Coil|=part.mechanic==CarUpgradePart.Mechanic.Slipstream;
        Generator|=part.mechanic==CarUpgradePart.Mechanic.DriftExit;
        Efficient|=part.mechanic==CarUpgradePart.Mechanic.EfficientBoost;
        Quick|=part.mechanic==CarUpgradePart.Mechanic.QuickService;
    }
}
