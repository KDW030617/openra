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
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenRA.Mods.Common.Traits;
using OpenRA.Support;

namespace OpenRA.Test
{
	[TestFixture]
	sealed class GenerateLeagueMapCommandTest
	{
		// The command is internal to the mod assembly, so it is accessed by name.
		static readonly Type CommandType = typeof(SlotMapActorsInfo).Assembly.GetType("OpenRA.Mods.Common.UtilityCommands.GenerateLeagueMapCommand", true);

		static IUtilityCommand Command() => (IUtilityCommand)Activator.CreateInstance(CommandType, true);

		static string Invoke(string method, bool duel) =>
			(string)CommandType.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, [duel]);

		static MiniYamlNode Player(bool duel) =>
			MiniYaml.FromString(Invoke("Rules", duel), "test").Single(n => n.Key == "Player");

		static MiniYamlNode Trait(MiniYamlNode player, string key) => player.Value.NodeWithKeyOrDefault(key);

		static string[] Keys(MiniYamlNode trait, string field) => trait.Value.NodeWithKey(field).Value.Nodes.Select(n => n.Key).ToArray();

		[TestCase(false)]
		[TestCase(true)]
		public void LeagueRulesIncludeShadow(bool duel)
		{
			Assert.That(Trait(Player(duel), "PolicyShadow"), Is.Not.Null);
		}

		[Test]
		public void DuelRulesDefineNormalVariants()
		{
			var player = Player(true);
			Assert.That(Trait(player, "ModularBot@DuelNormalFull").Value.NodeWithKey("Type").Value.Value, Is.EqualTo("n-full"));
			Assert.That(Trait(player, "ModularBot@DuelNormalGround").Value.NodeWithKey("Type").Value.Value, Is.EqualTo("n-ground"));
			Assert.That(Trait(player, "ModularBot@DuelNormalInfantry").Value.NodeWithKey("Type").Value.Value, Is.EqualTo("n-inf"));
			Assert.That(Trait(player, "GrantConditionOnBotOwner@duel-normal").Value.NodeWithKey("Condition").Value.Value, Is.EqualTo("enable-normal-ai"));
			Assert.That(
				Trait(player, "GrantConditionOnBotOwner@duel-ground").Value.NodeWithKey("Bots").Value.Value,
				Is.EqualTo("n-ground, n-ground-fog, h-hybrid, h-base"));
			Assert.That(Trait(player, "GrantConditionOnBotOwner@duel-inf").Value.NodeWithKey("Bots").Value.Value, Is.EqualTo("n-inf"));

			string[] airNaval = ["heli", "mh60", "mig", "yak", "ss", "msub", "dd", "ca", "pt"];
			var ground = Keys(Trait(player, "UnitBuilderBotModule@duel-ground"), "UnitsToBuild");
			Assert.That(ground, Has.Length.EqualTo(19));
			Assert.That(ground.Intersect(airNaval), Is.Empty);
			Assert.That(Keys(Trait(player, "UnitBuilderBotModule@duel-inf"), "UnitsToBuild"),
				Is.EquivalentTo((string[])["e1", "e2", "e3", "apc", "ftrk", "harv"]));

			var baseBuilder = Trait(player, "BaseBuilderBotModule@duel-ground");
			string[] airNavalBuildings = ["afld", "afld.ukraine", "hpad", "spen", "syrd"];
			string[] fields = ["BuildingLimits", "BuildingFractions", "BuildingDelays"];
			foreach (var field in fields)
				Assert.That(Keys(baseBuilder, field).Intersect(airNavalBuildings), Is.Empty, field);
			Assert.That(baseBuilder.Value.NodeWithKey("TechTypes").Value.Value, Is.EqualTo("dome, atek, stek, fix"));
			Assert.That(baseBuilder.Value.NodeWithKeyOrDefault("NavalProductionTypes"), Is.Null);

			Assert.That(Trait(player, "UnitBuilderBotModule@normal").Value.NodeWithKey("RequiresCondition").Value.Value,
				Is.EqualTo("enable-normal-ai && !duel-ground-ai && !duel-inf-ai"));
			Assert.That(Trait(player, "BaseBuilderBotModule@normal").Value.NodeWithKey("RequiresCondition").Value.Value,
				Is.EqualTo("enable-normal-ai && !duel-ground-ai"));
			Assert.That(Invoke("Messages", true), Does.Contain("bot-duel-n-ground ="));
		}

		// Normal and rush bot modules from mods/ra/rules/ai.yaml with their default conditions.
		static readonly (string Key, string Condition)[] NormalModules =
		[
			("ResourceMapBotModule", "enable-rush-ai || enable-normal-ai || enable-turtle-ai"),
			("SupportPowerBotModule", "enable-rush-ai || enable-normal-ai || enable-turtle-ai || enable-naval-ai"),
			("HarvesterBotModule@normal-turtle", "enable-normal-ai || enable-turtle-ai"),
			("BaseBuilderBotModule@normal", "enable-normal-ai"),
			("PowerDownBotModule", "enable-rush-ai || enable-normal-ai || enable-turtle-ai || enable-naval-ai"),
			("BuildingRepairBotModule", "enable-rush-ai || enable-normal-ai || enable-turtle-ai || enable-naval-ai"),
			("McvExpansionManagerBotModule@normal", "enable-normal-ai"),
			("SquadManagerBotModule@normal", "enable-normal-ai"),
			("UnitBuilderBotModule@normal", "enable-normal-ai"),
			("HarvesterBotModule@rush-naval", "enable-rush-ai || enable-naval-ai"),
			("BaseBuilderBotModule@rush", "enable-rush-ai"),
			("McvExpansionManagerBotModule@rush", "enable-rush-ai"),
			("SquadManagerBotModule@rush", "enable-rush-ai"),
			("UnitBuilderBotModule@rush", "enable-rush-ai"),
		];

		static string[] EnabledModules(MiniYamlNode player, string botType)
		{
			var conditions = player.Value.Nodes
				.Where(n => n.Key.StartsWith("GrantConditionOnBotOwner", StringComparison.Ordinal) &&
					n.Value.NodeWithKey("Bots").Value.Value.Split(',').Select(b => b.Trim()).Contains(botType))
				.ToDictionary(n => n.Value.NodeWithKey("Condition").Value.Value, _ => 1);

			var modules = NormalModules.ToDictionary(m => m.Key, m => m.Condition);
			foreach (var node in player.Value.Nodes)
			{
				var condition = node.Value.NodeWithKeyOrDefault("RequiresCondition");
				if (condition != null)
					modules[node.Key] = condition.Value.Value;
			}

			return modules.Where(m => new BooleanExpression(m.Value).Evaluate(conditions)).Select(m => m.Key).Order().ToArray();
		}

		static readonly string[] NativeGroundBase =
		[
			"BaseBuilderBotModule@duel-ground", "BuildingRepairBotModule", "HarvesterBotModule@normal-turtle",
			"McvExpansionManagerBotModule@normal", "PowerDownBotModule", "ResourceMapBotModule", "SupportPowerBotModule"
		];

		[TestCase("n-full", "BaseBuilderBotModule@normal", "SquadManagerBotModule@normal", "UnitBuilderBotModule@normal")]
		[TestCase("n-inf", "BaseBuilderBotModule@normal", "SquadManagerBotModule@normal", "UnitBuilderBotModule@duel-inf")]
		public void DuelNormalVariantsKeepModules(string botType, params string[] extra)
		{
			string[] shared = ["BuildingRepairBotModule", "HarvesterBotModule@normal-turtle", "McvExpansionManagerBotModule@normal",
				"PowerDownBotModule", "ResourceMapBotModule", "SupportPowerBotModule"];
			Assert.That(EnabledModules(Player(true), botType), Is.EquivalentTo(shared.Concat(extra)));
		}

		[TestCase("n-ground", "SquadManagerBotModule@normal", "UnitBuilderBotModule@duel-ground")]
		[TestCase("n-ground-fog", "BotVisibleTargetsOnly", "SquadManagerBotModule@normal", "UnitBuilderBotModule@duel-ground")]
		[TestCase("h-hybrid", "BotVisibleTargetsOnly", "PolicyBridgeBotModule", "SquadManagerBotModule@normal")]
		[TestCase("h-base", "BotVisibleTargetsOnly", "PolicyBridgeBotModule")]
		public void DuelGroundVariantsSelectModules(string botType, params string[] extra)
		{
			Assert.That(EnabledModules(Player(true), botType), Is.EquivalentTo(NativeGroundBase.Concat(extra)));
		}

		[Test]
		public void SquadOnlyHybridRunsNativeSquadsAndBridge()
		{
			var player = Player(true);
			Assert.That(EnabledModules(player, "h-squad"),
				Is.EquivalentTo((string[])["BotVisibleTargetsOnly", "PolicyBridgeBotModule", "SquadManagerBotModule@normal"]));

			string[] types = ["n-ground-fog", "h-hybrid", "h-base", "h-squad"];
			var defined = player.Value.Nodes.Where(n => n.Key.StartsWith("ModularBot@", StringComparison.Ordinal))
				.Select(n => n.Value.NodeWithKey("Type").Value.Value);
			Assert.That(defined, Is.SupersetOf(types));
			foreach (var type in types)
				Assert.That(Invoke("Messages", true), Does.Contain($"bot-duel-{type} ="));
		}

		static readonly string[] StockShared =
		[
			"BuildingRepairBotModule", "PowerDownBotModule", "ResourceMapBotModule", "SupportPowerBotModule"
		];

		static readonly string[] StockNormal =
		[
			"BaseBuilderBotModule@normal", "HarvesterBotModule@normal-turtle", "McvExpansionManagerBotModule@normal",
			"SquadManagerBotModule@normal", "UnitBuilderBotModule@normal"
		];

		static readonly string[] StockRush =
		[
			"BaseBuilderBotModule@rush", "HarvesterBotModule@rush-naval", "McvExpansionManagerBotModule@rush",
			"SquadManagerBotModule@rush", "UnitBuilderBotModule@rush"
		];

		[TestCase("normal-fog", false)]
		[TestCase("normal-fog-relay", false)]
		[TestCase("rush-fog", true)]
		[TestCase("rush-fog-relay", true)]
		[TestCase("normal-fog-v1", false)]
		[TestCase("rush-fog-v1", true)]
		public void FogVariantsKeepStockModules(string botType, bool rush)
		{
			var player = Player(true);
			var expected = StockShared.Concat(rush ? StockRush : StockNormal).Append("BotVisibleTargetsOnly");
			if (!botType.EndsWith("-v1", StringComparison.Ordinal))
				expected = expected.Append("BotKnownPlacement");

			if (botType.EndsWith("-relay", StringComparison.Ordinal))
				expected = expected.Append("PolicyBridgeBotModule@relay");

			Assert.That(EnabledModules(player, botType), Is.EquivalentTo(expected));
			Assert.That(player.Value.Nodes.Where(n => n.Key.StartsWith("ModularBot@", StringComparison.Ordinal))
				.Select(n => n.Value.NodeWithKey("Type").Value.Value), Does.Contain(botType));
			Assert.That(Invoke("Messages", true), Does.Contain($"bot-duel-{botType} ="));
		}

		[Test]
		public void RelayModuleWithholdsBotOrders()
		{
			var relay = Trait(Player(true), "PolicyBridgeBotModule@relay");
			Assert.That(relay.Value.NodeWithKey("RelayBotOrders").Value.Value, Is.EqualTo("true"));
			Assert.That(EnabledModules(Player(true), "normal"), Is.EquivalentTo(StockShared.Concat(StockNormal)));
		}

		[Test]
		public void FreeForAllRulesOmitDuelBots()
		{
			var player = Player(false);
			Assert.That(player.Value.Nodes.Select(n => n.Key), Has.None.Contains("Duel").And.None.Contains("duel-"));
			Assert.That(Invoke("Messages", false), Does.Not.Contain("n-full"));
		}

		[TestCase(true, "--generate-league-map", "1", "out")]
		[TestCase(true, "--generate-league-map", "1", "out", "--duel")]
		[TestCase(true, "--generate-league-map", "1", "out", "--size=64", "--duel", "--count=2", "--players=4")]
		[TestCase(false, "--generate-league-map", "1", "out", "--duel=1")]
		[TestCase(false, "--generate-league-map", "1", "out", "--dual")]
		[TestCase(false, "--generate-league-map", "1", "out", "--size=0")]
		[TestCase(true, "--generate-league-map", "1", "out", "--duel", "--terrain-set=water-free")]
		[TestCase(false, "--generate-league-map", "1", "out", "--terrain-set=wet")]
		[TestCase(false, "--generate-league-map", "1", "out", "--terrain-set=")]
		[TestCase(false, "--generate-league-map", "1", "out", "--terrain-set")]
		public void ValidatesArguments(bool valid, params string[] args)
		{
			Assert.That(Command().ValidateArguments(args), Is.EqualTo(valid));
		}

		static string TerrainType(string terrainSet, int seed) =>
			(string)CommandType.GetMethod("TerrainType", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, [terrainSet, seed]);

		[TestCase(0, "Plains")]
		[TestCase(5, "Mountains")]
		[TestCase(55708000, "Rocky")]
		[TestCase(-1, "Mountains")]
		[TestCase(-6, "Plains")]
		[TestCase(int.MinValue, "Rocky")]
		public void WaterFreeTerrainFollowsSeed(int seed, string expected)
		{
			Assert.That(TerrainType("water-free", seed), Is.EqualTo(expected));
			Assert.That(TerrainType(null, seed), Is.Null);
		}
	}
}
