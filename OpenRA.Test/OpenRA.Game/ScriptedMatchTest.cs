using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using OpenRA.Network;

namespace OpenRA.Test
{
	[TestFixture]
	sealed class ScriptedMatchTest
	{
		[Test]
		public void PlaybackPreservesFractionalIntervals()
		{
			foreach (var speed in new[] { 1, 2, 4, 8, 16, 20, 40 })
				Assert.That(Enumerable.Range(0, speed).Sum(i => OrderManager.PlaybackInterval(40, speed, i)), Is.EqualTo(40));

			Assert.That(OrderManager.PlaybackInterval(40, 1000, 0), Is.EqualTo(1));
		}

		[Test]
		public void SpectatorAcceptsSixteenAndMaximum()
		{
			Assert.DoesNotThrow(() => Game.SetScriptedSpectatorSpeed(null, 16));
			Assert.DoesNotThrow(() => Game.SetScriptedSpectatorSpeed(null, 1000));
			Assert.Throws<ArgumentOutOfRangeException>(() => Game.SetScriptedSpectatorSpeed(null, 0));
		}

		[Test]
		public void ParsesMatchOptions()
		{
			var options = new LaunchArguments(new Arguments("Launch.Seed=-1", "Launch.Spectate=true", "Launch.MaxTicks=100"));
			Assert.That(options.Seed, Is.EqualTo(-1));
			Assert.That(options.Spectate, Is.True);
			Assert.That(options.MaxTicks, Is.EqualTo(100));
			Assert.Throws<ArgumentException>(() => new LaunchArguments(new Arguments("Launch.MaxTicks=0")));
		}

		[Test]
		public void ParsesEpisodesAtSeedBoundary()
		{
			var options = new LaunchArguments(new Arguments("Launch.Map=arena", "Launch.Episodes=2", "Launch.Seed=2147483646"));
			Assert.That(options.Episodes, Is.EqualTo(2));
		}

		[TestCase("Launch.Map=arena", "Launch.Episodes=0", "Launch.Seed=1", "must be positive")]
		[TestCase("Launch.Map=arena", "Launch.Episodes=-1", "Launch.Seed=1", "must be positive")]
		[TestCase("Launch.Map=arena", "Launch.Episodes=2", "Launch.Seed=2147483647", "valid seed")]
		[TestCase("Launch.Map=arena", "Launch.Episodes=1", "Launch.Spectate=true", "requires Launch.Seed")]
		[TestCase("Launch.Replay=arena", "Launch.Episodes=1", "Launch.Seed=1", "requires Launch.Map")]
		public void RejectsInvalidEpisodeOptions(string map, string episodes, string seed, string error)
		{
			var exception = Assert.Throws<ArgumentException>(() => new LaunchArguments(new Arguments(map, episodes, seed)));
			Assert.That(exception.Message, Does.Contain(error));
		}

		[Test]
		public void RecordReplayAloneEnablesMatchCompletion()
		{
			var launch = new LaunchArguments(new Arguments("Launch.Map=arena", "Launch.RecordReplay=a.orarep"));
			var type = typeof(Game).Assembly.GetType("OpenRA.ScriptedMatch", true);
			using var match = (IDisposable)Activator.CreateInstance(type, launch, launch.Map, Array.Empty<Order>());
			Assert.That(match, Has.Property("RecordsResult").True);
		}

		[TestCase("Launch.URI=openra://127.0.0.1:1234")]
		[TestCase("Launch.Connect=127.0.0.1:1234")]
		[TestCase("Launch.Replay=input.orarep")]
		public void RecordReplayRejectsNonlocalLaunch(string option)
		{
			Assert.Throws<ArgumentException>(() =>
				new LaunchArguments(new Arguments("Launch.Map=arena", "Launch.RecordReplay=a.orarep", option)));
		}

		[Test]
		public void RecordReplayRequiresSingleLocalMatch()
		{
			var options = new LaunchArguments(new Arguments("Launch.Map=arena", "Launch.Episodes=1", "Launch.Seed=1", "Launch.RecordReplay=a.orarep"));
			Assert.That(options.RecordReplay, Is.EqualTo("a.orarep"));
			Assert.Throws<ArgumentException>(() => new LaunchArguments(new Arguments("Launch.RecordReplay=a.orarep")));
			Assert.Throws<ArgumentException>(() =>
				new LaunchArguments(new Arguments("Launch.Map=arena", "Launch.Episodes=2", "Launch.Seed=1", "Launch.RecordReplay=a.orarep")));
		}

		[TestCase("Multi1:rush", "Invalid bot slot")]
		[TestCase("Multi0:unknown", "Unknown bot type")]
		[TestCase("Multi0:rush,Multi0:rush", "Invalid bot slot")]
		[TestCase("Multi0", "Invalid bot slot")]
		public void RejectsInvalidBotAssignments(string bots, string error)
		{
			var launch = new LaunchArguments(new Arguments($"Launch.Bots={bots}"));
			var exception = Assert.Throws<ArgumentException>(() => ScriptedLobby.BuildOrders(launch, 0, ["Multi0"], ["rush"]));
			Assert.That(exception.Message, Does.Contain(error));
		}

		[TestCase("Multi0:rush:atlantis", "Unknown faction")]
		[TestCase("Multi0:rush:allies:extra", "Invalid bot slot")]
		[TestCase("Multi0:rush:", "Unknown faction")]
		public void RejectsInvalidBotFactions(string bots, string error)
		{
			var launch = new LaunchArguments(new Arguments($"Launch.Bots={bots}"));
			var exception = Assert.Throws<ArgumentException>(() => ScriptedLobby.BuildOrders(launch, 0, ["Multi0"], ["rush"], ["allies", "soviet"]));
			Assert.That(exception.Message, Does.Contain(error));
		}

		[Test]
		public void BuildsBotOrdersWithOptionalFaction()
		{
			var launch = new LaunchArguments(new Arguments("Launch.Bots=Multi0:rush:soviet,Multi2:normal:allies"));
			var orders = ScriptedLobby.BuildOrders(launch, 0, ["Multi0", "Multi2"], ["rush", "normal"], ["allies", "soviet", "england"]);
			var slotOrders = orders.Where(o => o.TargetString.StartsWith("slot_bot", StringComparison.Ordinal)).Select(o => o.TargetString);
			Assert.That(slotOrders, Is.EqualTo(new[] { "slot_bot Multi0 0 rush soviet", "slot_bot Multi2 0 normal allies" }));
		}

		[Test]
		public void RestoresIndependentEpisodeLobby()
		{
			var initial = new Session();
			initial.Clients.Add(new Session.Client { Index = 7, Slot = "Multi0" });
			var snapshot = initial.Serialize();
			var first = ScriptedLobby.Restore(snapshot, 123);
			first.Clients.Clear();
			var second = ScriptedLobby.Restore(snapshot, 124);
			Assert.That(first.GlobalSettings.RandomSeed, Is.EqualTo(123));
			Assert.That(second.GlobalSettings.RandomSeed, Is.EqualTo(124));
			Assert.That(second.ClientWithIndex(7).Slot, Is.EqualTo("Multi0"));
		}

		[Test]
		public void SerializesMatchResult()
		{
			var result = new MatchResult("map", 2, [new("Multi0", "rush", "france", "won")], "gameover", 50, 2, -5);
			using var json = JsonDocument.Parse(result.Serialize());
			Assert.That(json.RootElement.GetProperty("ticksPerSecond").GetDouble(), Is.EqualTo(25));
			Assert.That(json.RootElement.GetProperty("players")[0].GetProperty("outcome").GetString(), Is.EqualTo("won"));
		}

		[Test]
		public void SerializesEvaluationPlayerFields()
		{
			var player = new MatchPlayerResult("Multi2", "normal", "soviet", "lost")
			{
				EliminatedTick = 900,
				AssetValue = 4500,
				Produced = [new(124, "e1")]
			};
			var result = new MatchResult("map", 2, [player, new("Multi3", "rush", "soviet", "won")], "gameover", 50, 2, -5);
			using var json = JsonDocument.Parse(result.Serialize());
			var lost = json.RootElement.GetProperty("players")[0];
			Assert.That(lost.GetProperty("eliminatedTick").GetInt32(), Is.EqualTo(900));
			Assert.That(lost.GetProperty("assetValue").GetInt32(), Is.EqualTo(4500));
			Assert.That(lost.GetProperty("produced")[0].GetProperty("tick").GetInt32(), Is.EqualTo(124));
			Assert.That(lost.GetProperty("produced")[0].GetProperty("type").GetString(), Is.EqualTo("e1"));
			Assert.That(lost.GetProperty("firstEnemyBuildingDamageTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
			var won = json.RootElement.GetProperty("players")[1];
			Assert.That(won.GetProperty("eliminatedTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
			Assert.That(won.GetProperty("produced").GetArrayLength(), Is.Zero);
		}

		[Test]
		public void SerializesProductionLog()
		{
			var player = new MatchPlayerResult("Multi2", "n-inf", "soviet", "lost")
			{
				Started = [new(10, "e1"), new(12, "e3")],
				Cancelled = [new(20, "e3")],
				Pending = ["harv"]
			};
			var result = new MatchResult("map", 2, [player, new("Multi3", "rush", "soviet", "won")], "gameover", 50, 2, -5);
			using var json = JsonDocument.Parse(result.Serialize());
			var lost = json.RootElement.GetProperty("players")[0];
			Assert.That(lost.GetProperty("started")[1].GetProperty("tick").GetInt32(), Is.EqualTo(12));
			Assert.That(lost.GetProperty("started")[1].GetProperty("type").GetString(), Is.EqualTo("e3"));
			Assert.That(lost.GetProperty("cancelled")[0].GetProperty("type").GetString(), Is.EqualTo("e3"));
			Assert.That(lost.GetProperty("pending")[0].GetString(), Is.EqualTo("harv"));
			var won = json.RootElement.GetProperty("players")[1];
			Assert.That(won.GetProperty("started").GetArrayLength(), Is.Zero);
			Assert.That(won.GetProperty("cancelled").GetArrayLength(), Is.Zero);
			Assert.That(won.GetProperty("pending").GetArrayLength(), Is.Zero);
		}

		[Test]
		public void SerializesFogAuditOnlyWhenPresent()
		{
			var audited = new MatchPlayerResult("Multi0", "n-ground", "soviet", "won")
			{
				FogAudit = new MatchFogAudit(40, 7, 12, 1, [new(300, "AttackMove", "terrain", [10, 12], "fact")])
			};
			var result = new MatchResult("map", 2, [audited, new("Multi1", "h-squad", "soviet", "lost")], "gameover", 50, 2, -5);
			using var json = JsonDocument.Parse(result.Serialize());
			var audit = json.RootElement.GetProperty("players")[0].GetProperty("fogAudit");
			Assert.That(audit.GetProperty("orders").GetInt32(), Is.EqualTo(40));
			Assert.That(audit.GetProperty("actorTargets").GetInt32(), Is.EqualTo(7));
			Assert.That(audit.GetProperty("terrainTargets").GetInt32(), Is.EqualTo(12));
			Assert.That(audit.GetProperty("violations").GetInt32(), Is.EqualTo(1));
			var sample = audit.GetProperty("samples")[0];
			Assert.That(sample.GetProperty("tick").GetInt32(), Is.EqualTo(300));
			Assert.That(sample.GetProperty("order").GetString(), Is.EqualTo("AttackMove"));
			Assert.That(sample.GetProperty("kind").GetString(), Is.EqualTo("terrain"));
			Assert.That(sample.GetProperty("cell")[1].GetInt32(), Is.EqualTo(12));
			Assert.That(sample.GetProperty("actorType").GetString(), Is.EqualTo("fact"));
			Assert.That(json.RootElement.GetProperty("players")[1].TryGetProperty("fogAudit", out _), Is.False);
		}

		[Test]
		public void SerializesFogAuditCallsiteCounters()
		{
			var audited = new MatchPlayerResult("Multi0", "normal-fog", "soviet", "won")
			{
				FogAudit = new MatchFogAudit(40, 7, 12, 1, [])
				{
					HiddenActorTargets = 1,
					Callsites = new Dictionary<string, MatchFogCallsite> { ["squad.enemy"] = new(5, 0) },
				}
			};
			var result = new MatchResult("map", 2, [audited], "gameover", 50, 2, -5);
			using var json = JsonDocument.Parse(result.Serialize());
			var audit = json.RootElement.GetProperty("players")[0].GetProperty("fogAudit");
			Assert.That(audit.GetProperty("hiddenActorTargets").GetInt32(), Is.EqualTo(1));
			var callsite = audit.GetProperty("callsites").GetProperty("squad.enemy");
			Assert.That(callsite.GetProperty("hiddenRemoved").GetInt32(), Is.EqualTo(5));
			Assert.That(callsite.GetProperty("hiddenPassed").GetInt32(), Is.EqualTo(0));
		}

		[Test]
		public void AcceptsDuelBotTypes()
		{
			var launch = new LaunchArguments(new Arguments("Launch.Bots=Multi0:n-ground,Multi1:n-inf:soviet"));
			var orders = ScriptedLobby.BuildOrders(launch, 0, ["Multi0", "Multi1"], ["n-full", "n-ground", "n-inf"], ["allies", "soviet"]);
			Assert.That(orders.Select(o => o.TargetString), Does.Contain("slot_bot Multi1 0 n-inf soviet"));
		}
	}
}
