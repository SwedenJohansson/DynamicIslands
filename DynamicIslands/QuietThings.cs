using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Keepsakes a storyline gives once for good (TrophySpecs.Won; item 29250 for ever, 29251-29259 are left for more): never crafted, sold,
	/// found or named in a list. A builder can still put one in a chest by its item name. One that comes to a player whose bag is full, or who
	/// lies on the ground, is never dropped: it waits for them (kept with the player's rewards of this world) and comes when there is room.
	/// </summary>
	public static class QuietThings
	{
		public const int FirstIndex = 29250; const string Key = "quiet|owes|";
		static List<ExtraUpgrades.Upgrade> items;
		public static List<ExtraUpgrades.Upgrade> Items { get { return items ?? (items = TrophySpecs.Won.Select((s, i) => Trophies.Like(FirstIndex + i, s, s.Text + " Place it on the raft.", null)).ToList()); } }
		public static bool Is(string item) { return TrophySpecs.Won.Any(s => s.Name == item); }
		/// <summary>Left out of every list a player or a builder chooses from, with the computer's keepsakes.</summary>
		public static bool Hidden(Item_Base i) { return i != null && (Is(i.UniqueName) || PzWorld.Hidden(i)); }

		/// <summary>Into the bag, or kept for later. Returns what to say of it.</summary>
		internal static string Give(string item, int n)
		{
			int got = 0; while (got < n && Into(item)) got++;
			for (int i = got; i < n; i++) { int k = 0; while (QuestRewards.HasSeen(Key + item + "|" + k)) k++; QuestRewards.MarkSeen(Key + item + "|" + k); }
			next = Time.time + 2f; return ContentCatalog.ItemLabel(item) + " \u00D7" + n + (got < n ? " (waits until your bag has room)" : "");
		}

		static bool Into(string item)
		{
			Network_Player me = RAPI.GetLocalPlayer(); PlayerInventory bag = me != null ? me.Inventory : null;
			if (bag == null || me.PlayerScript == null || me.PlayerScript.IsDead || Players.Down(me) || ItemManager.GetItemByName(item) == null || !Room(bag)) return false;
			int had = bag.GetItemCount(item); bag.AddItem(item, 1); return bag.GetItemCount(item) > had;
		}
		/// <summary>An empty place in the bag (it doesn't stack).</summary>
		static bool Room(PlayerInventory bag) { return bag.allSlots.Any(s => s != null && s.IsEmpty && s.active && s.slotType != SlotType.Equipment); }

		/// <summary>How many still wait for this player (tests).</summary>
		internal static int Waiting { get { return QuestRewards.Seen(Key).Count(); } }

		static float next;
		/// <summary>Every frame (DynamicIslands.Update): what waits, as soon as there is room.</summary>
		internal static void Tick()
		{
			if (Time.time < next) return; next = Time.time + 2f; if (RAPI.GetLocalPlayer() == null) return;
			foreach (string key in QuestRewards.Seen(Key).ToList())
			{
				string item = key.Substring(Key.Length).Split('|')[0]; if (!Is(item) || !Into(item)) continue;
				QuestRewards.Unsee(key); SaveSoon.Request("a keepsake"); DynamicIslands.Notify(ContentCatalog.ItemLabel(item) + " is in your bag now", false, 5); return;
			}
		}
	}
}
