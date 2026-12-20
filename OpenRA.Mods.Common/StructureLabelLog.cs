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
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenRA.Mods.Common.Traits;

namespace OpenRA.Mods.Common
{
	// Privileged per-player structure snapshots for offline label extraction. Read-only: never feeds back into the simulation.
	public static class StructureLabelLog
	{
		const string LogVariable = "OPENRA_STRUCTURE_LABELS";
		public const int Interval = 600;
		static readonly string LogPath = Environment.GetEnvironmentVariable(LogVariable);
		static StreamWriter stream;
		static bool writeFailed;

		public static string Format(int tick, string player, IEnumerable<(string Type, int X, int Y)> structures,
			int killsCost, int deathsCost, int buildingsKilled, int unitsKilled)
		{
			return JsonSerializer.Serialize(new
			{
				tick,
				player,
				structures = structures.Select(s => new object[] { s.Type, s.X, s.Y }).ToArray(),
				killsCost,
				deathsCost,
				buildingsKilled,
				unitsKilled,
			});
		}

		public static void Tick(Actor playerActor)
		{
			var world = playerActor.World;
			if (writeFailed || string.IsNullOrEmpty(LogPath) || world.WorldTick % Interval != 0
				|| !playerActor.Owner.Playable || !Game.IsScriptedMatch(world))
				return;

			var owner = playerActor.Owner;
			var structures = world.Actors
				.Where(a => a.Owner == owner && a.IsInWorld && !a.IsDead && a.Info.HasTraitInfo<BuildingInfo>())
				.Select(a => (a.Info.Name, a.Location.X, a.Location.Y));
			var s = playerActor.TraitOrDefault<PlayerStatistics>();
			Write(Format(world.WorldTick, owner.InternalName, structures,
				s?.KillsCost ?? 0, s?.DeathsCost ?? 0, s?.BuildingsKilled ?? 0, s?.UnitsKilled ?? 0));
		}

		static void Write(string line)
		{
			try
			{
				if (stream == null)
				{
					var directory = Path.GetDirectoryName(Path.GetFullPath(LogPath));
					if (!string.IsNullOrEmpty(directory))
						Directory.CreateDirectory(directory);

					stream = new StreamWriter(new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.Read));
				}

				stream.WriteLine(line);
				stream.Flush();
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
			{
				writeFailed = true;
				Log.Write("debug", $"Structure label log disabled: {e.Message}");
			}
		}
	}
}
