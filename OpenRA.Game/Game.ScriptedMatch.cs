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
using System.IO;
using System.Linq;
using OpenRA.Network;
using OpenRA.Widgets;

namespace OpenRA
{
	public static partial class Game
	{
		static ScriptedMatch scriptedMatch;

		public static event Action<World, string> ScriptedMatchEnding;

		public static bool IsScriptedMatch(World world) =>
			scriptedMatch?.RecordsResult == true && world.Type == WorldType.Regular && IsCurrentWorld(world);

		public static bool HasScriptedSpectatorControls(World world) =>
			scriptedMatch?.Launch is { Spectate: true, SpectatorControls: true, Unthrottled: false }
			&& Settings.Game.Platform != "Null" && world.Type == WorldType.Regular && world.LocalPlayer == null
			&& scriptedMatch.SpectatorOrderManager == OrderManager && IsCurrentWorld(world);

		public static int GetScriptedSpectatorSpeed(World world) =>
			HasScriptedSpectatorControls(world) ? scriptedMatch.SpectatorSpeed : 1;

		public static void SetScriptedSpectatorSpeed(World world, int speed)
		{
			if (speed is not (1 or 2 or 4 or 8 or 16 or 20 or 40 or 1000))
				throw new ArgumentOutOfRangeException(nameof(speed));

			if (HasScriptedSpectatorControls(world))
				scriptedMatch.SpectatorSpeed = speed;
		}

		public static bool IsSeededUnthrottledMatch(World world) =>
			ScriptedSeed != null && scriptedMatch.Launch.Unthrottled && world.Type == WorldType.Regular && IsCurrentWorld(world);

		internal static int? ScriptedSeed => scriptedMatch?.Seed;

		public static void FailScriptedMatch(string error)
		{
			if (scriptedMatch?.RecordsResult == true)
				scriptedMatch.Error ??= error ?? "The scripted match failed.";
		}

		public static void LoadMap(string launchMap, LaunchArguments launch = null)
		{
			var map = ModData.MapCache.SingleOrDefault(m => m.Uid == launchMap || Path.GetFileName(m.Path) == launchMap);
			if (map == null)
				throw new ArgumentException($"Could not find map '{launchMap}'.");

			launch ??= new LaunchArguments(null);
			var orders = ScriptedLobby.BuildOrders(launch, 0,
				map.Players.Players.Values.Where(p => p.Playable && p.AllowBots).Select(p => p.Name),
				map.PlayerActorInfo.TraitInfos<Traits.IBotInfo>().Select(b => b.Type),
				map.WorldActorInfo.TraitInfos<Traits.FactionInfo>().Select(f => f.InternalName));

			scriptedMatch = new ScriptedMatch(launch, map.Uid, orders);
			StartScriptedEpisode();
		}

		static ScriptedMatch GetHeadlessBatch(Map map, WorldType type)
		{
			var match = scriptedMatch;
			if (match?.Launch.Episodes is not > 1 || !match.Launch.Unthrottled || Settings.Game.Platform != "Null"
				|| type != WorldType.Regular || map.Uid != match.Map)
				return null;

			if (match.InitialLobby == null)
			{
				match.InitialLobby = OrderManager.LobbyInfo.Serialize();
				match.LocalClientId = OrderManager.Connection.LocalClientId;
			}

			return match;
		}

		static void StartScriptedEpisode()
		{
			var match = scriptedMatch;
			match.Begin();
			match.CancelLobbySetup = StartLocalLobby(match.Map, match.Orders, match.Seed,
				recordReplay: match.Launch.Episodes == null && match.ReplayName == null, mapStatusCache: match.MapStatusCache);
			if (match.ReplayName != null && OrderManager.Connection is NetworkConnection connection)
				connection.StartRecording(() => match.ReplayName);
			if (match.Launch.SpectatorControls)
				match.SpectatorOrderManager = OrderManager;
		}

		static void CheckScriptedMatch()
		{
			var match = scriptedMatch;
			if (match?.RecordsResult != true || match.Ending)
				return;

			var world = OrderManager?.World;
			if (world?.Type != WorldType.Regular)
			{
				world = null;
				if (match.LobbyTimedOut)
					FailScriptedMatch($"The local match did not start within {ScriptedMatch.LobbyTimeoutSeconds} seconds. Check required map slots and lobby options.");
			}

			var reason = match.Error != null ? "error" : world?.IsGameOver == true ? "gameover"
				: world?.WorldTick >= match.Launch.MaxTicks ? "timeout" : null;
			if (reason == null)
				return;

			match.Ending = true;
			match.MatchTimer.Stop();
			match.ServerWait.Stop();

			try
			{
				try
				{
					ScriptedMatchEnding?.Invoke(world, reason);
				}
				catch (Exception e)
				{
					FailScriptedMatch(e.Message);
				}

				match.WriteResult(world, OrderManager?.LobbyInfo.GlobalSettings.RandomSeed, reason);
			}
			finally
			{
				match.Dispose();
				OrderManager?.Dispose();
				try
				{
					match.SaveReplay();
				}
				catch (Exception e)
				{
					Log.Write("debug", $"Could not save the scripted match replay: {e.Message}");
				}

				server?.ShutdownAndWait();
				server = null;

				Ui.ResetAll();
				worldRenderer?.Dispose();
				worldRenderer = null;

				delayedActions = new Primitives.ActionQueue();
			}

			if (match.Error != null)
			{
				Log.Write("debug", match.Error);
				state = RunStatus.Error;
			}
			else if (match.MoveNext())
			{
				if (match.InitialLobby != null)
				{
					// A local server projects orders one frame ahead, as does EchoConnection.
					match.Begin();
					var lobby = ScriptedLobby.Restore(match.InitialLobby, match.Seed.Value);
					JoinInner(new OrderManager(new EchoConnection(match.LocalClientId)) { LobbyInfo = lobby });
					StartGame(match.Map, WorldType.Regular);
				}
				else
				{
					JoinLocal();
					StartScriptedEpisode();
				}

				return;
			}
			else
				Exit();

			match.Sequences?.Dispose();
			scriptedMatch = null;
		}
	}
}
