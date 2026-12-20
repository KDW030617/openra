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
using OpenRA.Graphics;
using OpenRA.Network;
using OpenRA.Widgets;

namespace OpenRA.Mods.Common.Widgets.Logic
{
	static class ObserverPlaybackControls
	{
		static readonly int[] Speeds = [1, 2, 4, 8, 16, 20, 40, 1000];

		sealed class SpeakerIcon : ImageWidget
		{
			public SpeakerIcon()
			{
				ImageCollection = "sidebar-bits";
				ImageName = "indicator-muted";
				Bounds.Y = 2;
				Bounds.Height = 24;
			}

			public override void Draw()
			{
				// The first 15 pixels of the RA mute icon contain just the speaker.
				Bounds.Width = Game.Settings.Sound.Mute ? 26 : 15;
				Bounds.X = (Parent.Bounds.Width - Bounds.Width) / 2;
				Game.Renderer.EnableScissor(RenderBounds);
				base.Draw();
				Game.Renderer.DisableScissor();
			}
		}

		public static void Bind(Widget widget, World world, OrderManager orderManager, WorldRenderer worldRenderer)
		{
			var live = Game.HasScriptedSpectatorControls(world);

			var container = widget.Get("REPLAY_PLAYER");
			var background = widget.Parent.GetOrNull("OBSERVER_CONTROL_BG");
			if (background != null)
				background.Bounds.Height += container.Bounds.Height;

			container.Visible = true;
			var play = widget.Get<ButtonWidget>("BUTTON_PLAY");
			var pause = widget.Get<ButtonWidget>("BUTTON_PAUSE");
			var ticks = live ? 0 : ((ReplayConnection)orderManager.Connection).TickCount;
			bool Disabled() => !live && (orderManager.IsOutOfSync || orderManager.NetFrameNumber >= ticks);
			void Resume() => world.ReplayTimestep = Math.Max(1, world.Timestep / world.ReplaySpeed);

			if (live)
			{
				pause.Visible = play.Visible = false;
				var sidebar = widget.Parent.GetOrNull("SIDEBAR_BACKGROUND_TOP");
				var rightInset = sidebar == null ? 0 : Game.Renderer.Resolution.Width - sidebar.RenderBounds.Left;
				worldRenderer.Viewport.FrameMap(rightInset, sidebar == null ? 0 : 110);
			}
			else
			{
				pause.IsVisible = () => world.ReplayTimestep != 0 && !Disabled();
				pause.OnClick = () => world.ReplayTimestep = 0;
				play.IsVisible = () => world.ReplayTimestep == 0 || Disabled();
				play.IsDisabled = Disabled;
				play.OnClick = Resume;
			}

			var slow = widget.Get<ButtonWidget>("BUTTON_SLOW");
			var maximum = widget.Get<ButtonWidget>("BUTTON_MAXIMUM");
			var left = live ? play.Bounds.X : slow.Bounds.X;
			if (Game.ModData.Manifest.Id == "ra")
			{
				var audio = maximum.Clone();
				audio.Id = "BUTTON_AUDIO";
				audio.Bounds.X = live ? play.Bounds.X : play.Bounds.Right + 3;
				audio.Bounds.Y = play.Bounds.Y;
				audio.Bounds.Width = 32;
				audio.Bounds.Height = play.Bounds.Height;
				audio.GetText = () => "";
				audio.GetTooltipText = () => FluentProvider.GetMessage("checkbox-mute-sound-container");
				audio.OnClick = MuteHotkeyLogic.ToggleMute;
				audio.IsDisabled = () => Game.Sound.DummyEngine;
				audio.IsHighlighted = () => Game.Settings.Sound.Mute;
				audio.AddChild(new SpeakerIcon());
				maximum.Parent.AddChild(audio);
				left = audio.Bounds.Right + 3;
			}

			var width = (maximum.Bounds.Right - left + 2) / 4;
			var height = (container.Bounds.Height - 6) / 2;
			for (var i = 0; i < Speeds.Length; i++)
			{
				var speed = Speeds[i];
				var button = speed switch
				{
					1 => widget.Get<ButtonWidget>("BUTTON_REGULAR"),
					2 => widget.Get<ButtonWidget>("BUTTON_FAST"),
					4 => slow,
					1000 => maximum,
					_ => maximum.Clone()
				};

				if (i is >= 3 and <= 6)
				{
					button.Id = $"PLAYBACK_SPEED_{speed}";
					button.Key = new();
					maximum.Parent.AddChild(button);
				}

				if (button == slow)
					button.Key = new();

				button.Bounds.X = left + i % 4 * width;
				button.Bounds.Y = 2 + i / 4 * (height + 2);
				button.Bounds.Width = width - 2;
				button.Bounds.Height = height;
				var label = speed == 1000 ? "MAX" : FormattableString.Invariant($"{speed}×");
				button.GetText = () => label;
				button.GetTooltipText = () => label;
				button.IsDisabled = Disabled;
				button.IsHighlighted = () => (live ? Game.GetScriptedSpectatorSpeed(world) : world.ReplaySpeed) == speed;
				button.OnClick = () =>
				{
					if (live)
						Game.SetScriptedSpectatorSpeed(world, speed);
					else
					{
						world.ReplaySpeed = speed;
						if (world.ReplayTimestep != 0)
							Resume();
					}
				};
			}
		}
	}
}
