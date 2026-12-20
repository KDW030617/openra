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

using NUnit.Framework;
using OpenRA.Mods.Common;

namespace OpenRA.Test
{
	[TestFixture]
	sealed class StructureLabelLogTest
	{
		[Test]
		public void FormatsSnapshotLine()
		{
			var line = StructureLabelLog.Format(1200, "Multi1", [("fact", 10, 20), ("powr", 13, 21)], 900, 300, 1, 4);
			Assert.That(line, Is.EqualTo(
				"{\"tick\":1200,\"player\":\"Multi1\",\"structures\":[[\"fact\",10,20],[\"powr\",13,21]]," +
				"\"killsCost\":900,\"deathsCost\":300,\"buildingsKilled\":1,\"unitsKilled\":4}"));
		}

		[Test]
		public void FormatsEmptySnapshot()
		{
			Assert.That(StructureLabelLog.Format(0, "Multi0", [], 0, 0, 0, 0), Is.EqualTo(
				"{\"tick\":0,\"player\":\"Multi0\",\"structures\":[],\"killsCost\":0,\"deathsCost\":0,\"buildingsKilled\":0,\"unitsKilled\":0}"));
		}
	}
}
