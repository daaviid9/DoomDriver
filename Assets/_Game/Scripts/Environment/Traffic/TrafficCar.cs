namespace DoomDriver.Traffic
{
    /// <summary>
    /// Plain driving state of one traffic car. Z is measured along the road relative to the world origin the
    /// player sits at (on a fork it keeps counting along the branch, as if the road were straight).
    /// Written only by TrafficSimulation; TrafficVehicle turns it into a transform.
    /// </summary>
    public sealed class TrafficCar
    {
        public int Id { get; internal set; }
        public float HalfLength { get; internal set; }
        public int Lane { get; internal set; }
        public float X { get; internal set; }
        public float Yaw { get; internal set; }
        public float Z { get; internal set; }
        public float Speed { get; internal set; }
        public float CruiseSpeed { get; internal set; }
        public TrafficVehicleClass VehicleClass { get; internal set; }
        public float TurnSpeed { get; internal set; }
        public LaneChangeManeuver Maneuver;
        public float VoluntaryTimer { get; internal set; }
        /// <summary>Seconds left in which the car makes way for a player who flashed the high beams.</summary>
        public float YieldTimer { get; internal set; }

        /// <summary>Fork branch this car takes: -1 left, +1 right, 0 undecided / no fork.</summary>
        public int Branch { get; internal set; }
        /// <summary>Lane the car entered the fork from (used to evaluate its ForkTrafficPath until CompleteTurn).</summary>
        public int ForkEntryLane { get; internal set; }
        /// <summary>True once the car is glued to the fork chunk and follows a ForkTrafficPath.</summary>
        public bool IsOnForkPath { get; internal set; }
        /// <summary>True for cars placed on a branch before the player commits to it.</summary>
        public bool IsWaitingOnBranch { get; internal set; }

        public TurnSignal Signal { get; internal set; }
        public bool IsBraking { get; internal set; }

        public float MinZ => Z - HalfLength;
        public float MaxZ => Z + HalfLength;

        /// <summary>Lanes this car takes; both of them from the first blink until the merge is finished.</summary>
        public int LaneMask => Maneuver.IsActive
            ? RoadLanes.Bit(Maneuver.FromLane) | RoadLanes.Bit(Maneuver.ToLane)
            : RoadLanes.Bit(Lane);
    }

    /// <summary>What the traffic needs to know about the player and the road, sampled once per frame.</summary>
    public struct TrafficWorldState
    {
        public float PlayerX;
        public float PlayerHalfWidth;
        public float PlayerZ;
        public float PlayerMinZ;
        public float PlayerMaxZ;
        /// <summary>Speed at which the world moves past the player.</summary>
        public float PlayerSpeed;

        public bool HasFork;
        public float ForkCenterZ;
        public bool IsTurning;
        /// <summary>Branch the player is turning onto (-1 left, +1 right).</summary>
        public int TurnBranch;
        public float SecondsSinceTurn;

        /// <summary>Z of the delivery finish line, PositiveInfinity when there is none.</summary>
        public float FinishZ;
    }
}
