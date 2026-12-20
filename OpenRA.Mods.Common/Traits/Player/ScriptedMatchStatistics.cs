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
using System.Linq;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	[TraitLocation(SystemActors.Player)]
	[Desc("Passively records evaluation statistics for scripted match result files. Has no gameplay effect.")]
	public class ScriptedMatchStatisticsInfo : TraitInfo
	{
		public override object Create(ActorInitializer init) { return new ScriptedMatchStatistics(init.Self); }
	}

	public class ScriptedMatchStatistics : IScriptedMatchStatistics, ITick, INotifyOtherProduction, INotifyAppliedDamage, INotifyWinStateChanged
	{
		readonly Actor self;
		readonly List<MatchProducedUnit> produced = [];
		readonly List<MatchProducedUnit> started = [];
		readonly List<MatchProducedUnit> cancelled = [];
		HashSet<ProductionItem> queued = [];
		HashSet<ProductionItem> scratch = [];
		PlayerResources resources;

		public int? EliminatedTick { get; private set; }
		public int? FirstEnemyBuildingDamageTick { get; private set; }
		public IReadOnlyList<MatchProducedUnit> Produced => produced;
		public IReadOnlyList<MatchProducedUnit> Started => started;
		public IReadOnlyList<MatchProducedUnit> Cancelled => cancelled;
		public MatchFogAudit FogAudit => self.TraitsImplementing<ModularBot>().Select(b => b.FogAudit?.Result()).FirstOrDefault(r => r != null);
		public MatchTokenAudit TokenAudit => PolicyTokenAudit.Result(self.Owner);
		public IReadOnlyList<string> Pending => OwnQueues().SelectMany(q => q.AllQueued()).Select(i => i.Item).ToArray();

		public MatchFinalState FinalState
		{
			get
			{
				var structures = self.World.Actors
					.Where(a => a.Owner == self.Owner && a.IsInWorld && !a.IsDead && a.Info.HasTraitInfo<BuildingInfo>())
					.Select(a => new MatchStructure(a.Info.Name, [a.Location.X, a.Location.Y]))
					.ToArray();
				var s = self.TraitOrDefault<PlayerStatistics>();
				return new MatchFinalState(structures.Length, structures, s?.BuildingsKilled ?? 0, s?.BuildingsDead ?? 0,
					s?.UnitsKilled ?? 0, s?.UnitsDead ?? 0, s?.ArmyValue ?? 0, s?.AssetsValue ?? 0, s?.KillsCost ?? 0, s?.DeathsCost ?? 0);
			}
		}

		public ScriptedMatchStatistics(Actor self)
		{
			this.self = self;
		}

		public int AssetValue
		{
			get
			{
				resources ??= self.TraitOrDefault<PlayerResources>();
				var value = resources != null ? resources.Cash + resources.Resources : 0;
				foreach (var a in self.World.Actors)
					if (a.Owner == self.Owner && a.IsInWorld && !a.IsDead)
						value += a.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0;

				return value;
			}
		}

		IEnumerable<ProductionQueue> OwnQueues() =>
			self.World.ActorsWithTrait<ProductionQueue>().Where(q => q.Actor.Owner == self.Owner).Select(q => q.Trait);

		void ITick.Tick(Actor self)
		{
			// Diff queued item objects each tick: new objects started, vanished unfinished objects were cancelled.
			var tick = self.World.WorldTick;
			scratch.Clear();
			foreach (var queue in OwnQueues())
				foreach (var item in queue.AllQueued())
					if (scratch.Add(item) && !queued.Contains(item))
						started.Add(new MatchProducedUnit(tick, item.Item));

			foreach (var item in queued)
				if (!scratch.Contains(item) && !item.Done)
					cancelled.Add(new MatchProducedUnit(tick, item.Item));

			(queued, scratch) = (scratch, queued);
			StructureLabelLog.Tick(self);
		}

		void INotifyOtherProduction.UnitProducedByOther(Actor self, Actor producer, Actor produced, string productionType, TypeDictionary init)
		{
			if (produced.Owner == self.Owner)
				this.produced.Add(new MatchProducedUnit(self.World.WorldTick, produced.Info.Name));
		}

		void INotifyAppliedDamage.AppliedDamage(Actor self, Actor damaged, AttackInfo e)
		{
			// Health notifies the attacker's player actor, so self is the attacking actor here.
			if (FirstEnemyBuildingDamageTick != null || e.Damage.Value <= 0 || damaged.Owner == null)
				return;

			if (self.Owner == this.self.Owner && damaged.Owner.RelationshipWith(self.Owner) == PlayerRelationship.Enemy
				&& damaged.Info.HasTraitInfo<BuildingInfo>())
				FirstEnemyBuildingDamageTick = self.World.WorldTick;
		}

		void INotifyWinStateChanged.OnPlayerWon(Player player) { }

		void INotifyWinStateChanged.OnPlayerLost(Player player)
		{
			EliminatedTick = player.World.WorldTick;
		}
	}
}
