#region Copyright & License Information
/*
 * Copyright (c) The OpenRA Developers and Contributors
 * This file is part of OpenRA, which is free software. It is made
 * available to you under the terms of the GNU General Public License
 * as published by the Free Software Foundation, either version 3 of
 * the License, or (at your option) any later version. For more
 * information, see COPYING.
 */
#endregion

using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenRA
{
	public sealed record MatchProducedUnit(int Tick, string Type);

	public sealed record MatchFogViolation(int Tick, string Order, string Kind, int[] Cell, string ActorType);

	/// <summary>Counts of bot orders that target enemies or terrain, and those that used information hidden by the fog.</summary>
	public sealed record MatchFogAudit(int Orders, int ActorTargets, int TerrainTargets, int Violations, IReadOnlyList<MatchFogViolation> Samples)
	{
		/// <summary>Orders whose target actor is an enemy the player neither sees nor remembers.</summary>
		public int HiddenActorTargets { get; init; }

		/// <summary>Hidden, non-frozen enemies each fog-filtered bot callsite removed or let through, by callsite id.</summary>
		public IReadOnlyDictionary<string, MatchFogCallsite> Callsites { get; init; } = new Dictionary<string, MatchFogCallsite>();
	}

	public sealed record MatchFogCallsite(int HiddenRemoved, int HiddenPassed);

	/// <summary>Counts of enemy and frozen observation tokens re-checked against the player's fog, and those that failed the check.</summary>
	public sealed record MatchTokenAudit(int Observations, int EnemyTokens, int FrozenTokens, int Violations)
	{
		public int EnemyViolations { get; init; }
		public int FrozenViolations { get; init; }
		public int PlacementBlockerOutsideKnowledge { get; init; }
		public IReadOnlyList<MatchTokenSample> Samples { get; init; } = [];
	}

	/// <summary>Visibility inputs of one failed token check; null where the input does not apply.</summary>
	public sealed record MatchTokenSample(int Tick, string Kind, string ActorType, string Owner, int CellX, int CellY)
	{
		public bool ReportedCellVisible { get; init; }
		public bool? CenterCellVisible { get; init; }
		public bool? AnyOccupiedCellVisible { get; init; }
		public bool? FootprintAnyVisible { get; init; }
		public bool? FrozenVisibleFlag { get; init; }
		public bool? ActorCurrentlyVisible { get; init; }
		public bool Explored { get; init; }
		public bool? Airborne { get; init; }
	}

	public sealed record MatchStructure(string Type, int[] Cell);

	/// <summary>Log-only snapshot of a player's surviving structures and kill statistics when the match ends.</summary>
	public sealed record MatchFinalState(int StructureCount, IReadOnlyList<MatchStructure> Structures,
		int BuildingsKilled, int BuildingsDead, int UnitsKilled, int UnitsDead, int ArmyValue, int AssetsValue, int KillsCost, int DeathsCost);

	/// <summary>Evaluation-only per-player statistics, implemented by a player actor trait.</summary>
	public interface IScriptedMatchStatistics
	{
		int? EliminatedTick { get; }
		int AssetValue { get; }
		IReadOnlyList<MatchProducedUnit> Produced { get; }
		IReadOnlyList<MatchProducedUnit> Started { get; }
		IReadOnlyList<MatchProducedUnit> Cancelled { get; }
		IReadOnlyList<string> Pending { get; }
		int? FirstEnemyBuildingDamageTick { get; }
		MatchFogAudit FogAudit { get; }
		MatchTokenAudit TokenAudit { get; }
		MatchFinalState FinalState { get; }
	}

	public sealed record MatchPlayerResult(string Slot, string BotType, string Faction, string Outcome)
	{
		public int? EliminatedTick { get; init; }
		public int AssetValue { get; init; }
		public IReadOnlyList<MatchProducedUnit> Produced { get; init; } = [];
		public int? FirstEnemyBuildingDamageTick { get; init; }
		public IReadOnlyList<MatchProducedUnit> Started { get; init; } = [];
		public IReadOnlyList<MatchProducedUnit> Cancelled { get; init; } = [];
		public IReadOnlyList<string> Pending { get; init; } = [];

		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public MatchFogAudit FogAudit { get; init; }

		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public MatchTokenAudit TokenAudit { get; init; }

		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public MatchFinalState FinalState { get; init; }
	}

	public sealed record MatchResult(string Map, int Seed, MatchPlayerResult[] Players, string EndReason,
		int WorldTicks, double WallSeconds, int SyncHash, double ServerWaitSeconds = 0)
	{
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public string Error { get; init; }

		public double TicksPerSecond => WallSeconds > 0 ? WorldTicks / WallSeconds : 0;

		public string Serialize() => JsonSerializer.Serialize(this, JsonSerializerOptions.Web);
	}
}
