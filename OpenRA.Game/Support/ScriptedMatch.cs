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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using OpenRA.Network;
using OpenRA.Server;

namespace OpenRA
{
	sealed class ScriptedMatch(LaunchArguments launch, string map, IReadOnlyList<Order> orders) : IDisposable
	{
		public const int LobbyTimeoutSeconds = 10;

		public LaunchArguments Launch { get; } = launch;
		public string Map { get; } = map;
		public IReadOnlyList<Order> Orders { get; } = orders;
		public bool LobbyTimedOut => Game.RunTime >= lobbyDeadline;
		public bool RecordsResult => Launch.Episodes != null || Launch.ResultFile != null || Launch.MaxTicks != null || ReplayName != null;
		public int? Seed => Launch.Seed + episode;

		// A unique name keeps the recorder's file in the support directory identifiable.
		public string ReplayName { get; } = string.IsNullOrEmpty(launch.RecordReplay) ? null : $"scripted-{Guid.NewGuid():N}";

		// Each episode joins the previous server thread before reusing its map validation results.
		public readonly MapStatusCache MapStatusCache = launch.Episodes != null ? new MapStatusCache(Game.ModData, null, false) : null;
		public readonly Stopwatch MatchTimer = new();
		public readonly Stopwatch ServerWait = new();
		public Graphics.SequenceSet Sequences;
		public string InitialLobby;
		public int LocalClientId;
		public OrderManager SpectatorOrderManager;
		public int SpectatorSpeed { get; set; }
		public string Error;
		public bool Ending;
		public Action CancelLobbySetup;

		long lobbyDeadline;
		int episode;
		int lastTracedTick;
		StreamWriter trace;

		public void Begin()
		{
			lobbyDeadline = Game.RunTime + 1000 * LobbyTimeoutSeconds;
			MatchTimer.Reset();
			ServerWait.Reset();
			lastTracedTick = 0;
			SpectatorSpeed = 1;
			Ending = false;
			if (Launch.SyncTrace != null)
				trace = new StreamWriter(Launch.SyncTrace, append: true);
		}

		public bool MoveNext()
		{
			return ++episode < Launch.Episodes;
		}

		public void SaveReplay()
		{
			if (ReplayName == null)
				return;

			var mod = Game.ModData.Manifest;
			var source = Path.Combine(Platform.SupportDir, "Replays", mod.Id, mod.Metadata.Version, ReplayName + ".orarep");
			if (!File.Exists(source))
			{
				Log.Write("debug", $"No replay was recorded for {Launch.RecordReplay}.");
				return;
			}

			var target = Path.GetFullPath(Launch.RecordReplay);
			Directory.CreateDirectory(Path.GetDirectoryName(target));
			File.Move(source, target, true);
		}

		public void Trace(World world)
		{
			if (trace == null || lastTracedTick == world.WorldTick)
				return;

			trace.WriteLine(FormattableString.Invariant($"{world.WorldTick},{world.SyncHash()}"));
			lastTracedTick = world.WorldTick;
		}

		public void WriteResult(World world, int? serverSeed, string reason)
		{
			if (Launch.ResultFile == null)
				return;

			var players = world?.Players.Where(p => p.Playable).Select(PlayerResult).ToArray();
			var result = new MatchResult(Map, Seed ?? serverSeed ?? 0, players ?? [], Error == null ? reason : "error",
				world?.WorldTick ?? 0, MatchTimer.Elapsed.TotalSeconds, world?.SyncHash() ?? 0, ServerWait.Elapsed.TotalSeconds)
			{
				Error = Error
			};

			if (Launch.Episodes != null)
				File.AppendAllText(Launch.ResultFile, result.Serialize() + Environment.NewLine);
			else
				File.WriteAllText(Launch.ResultFile, result.Serialize());
		}

		static MatchPlayerResult PlayerResult(Player p)
		{
			var stats = p.PlayerActor.TraitOrDefault<IScriptedMatchStatistics>();
			return new MatchPlayerResult(p.PlayerReference.Name, p.BotType, p.Faction.InternalName,
				p.WinState == WinState.Undefined ? "undecided" : p.WinState.ToString().ToLowerInvariant())
			{
				EliminatedTick = stats?.EliminatedTick,
				AssetValue = stats?.AssetValue ?? 0,
				Produced = stats?.Produced.ToArray() ?? [],
				FirstEnemyBuildingDamageTick = stats?.FirstEnemyBuildingDamageTick,
				Started = stats?.Started.ToArray() ?? [],
				Cancelled = stats?.Cancelled.ToArray() ?? [],
				Pending = stats?.Pending.ToArray() ?? [],
				FogAudit = stats?.FogAudit,
				TokenAudit = stats?.TokenAudit,
				FinalState = stats?.FinalState
			};
		}

		public void Dispose()
		{
			CancelLobbySetup?.Invoke();
			CancelLobbySetup = null;
			trace?.Dispose();
			trace = null;
		}
	}
}
