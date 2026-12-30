using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Upgrade = DynamicIslands.Editor.ExtraUpgrades.Upgrade;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Nineteen more fish for Raft's fishing rod: ten common ones, four large ones and five special ones, up to the moonfish (one fish in 1000).
	/// Each is a copy of one of Raft's own fish (raw and grilled), so all that Raft does with that one works: grills, eating,
	/// storage, trays; what Raft keeps lists for (what a grill, a cooking pot, a trophy board and a biofuel tank take) learns
	/// them here. Items 29350-29379 and the large ones 29390-29397; models Fish... and Fish...Cooked (tools/monsters/Models/Fish2.cs, Fish3.cs).
	/// </summary>
	public static class NewFish
	{
		public const int FirstIndex = 29350, CommonIndex = 29360, LargeIndex = 29390; // (29380-29389 are the aquarium's)

		/// <summary>
		/// When a fish bites best. Share: how much of an ordinary voyage it is so; More: how many times as often it bites then. The rest of
		/// the time it bites Less often, by just as much that over the whole voyage it comes as often as its Chance says.
		/// Night: 20:00 to 4:00 on Raft's clock (8 of 24 hours). Raft's weathers come equally often and last 10-15 (clear), 5-7 (calm), 4-6 (big
		/// waves) and 4-6 minutes (rain): rain is 17.5% of the time, rain and big waves 35%. Near an island: 30% is an estimate.
		/// </summary>
		public sealed class Taste
		{
			public string Hint; public float Share, More; public Func<bool> Now;
			public float Less { get { return (1f - More * Share) / (1f - Share); } }
			/// <summary>Tests: so or not, whatever the world says.</summary>
			internal bool? Test; int frame = -1; bool so;
			public bool Is
			{
				get
				{
					if (Test.HasValue) return Test.Value;
					if (frame != Time.frameCount) { frame = Time.frameCount; try { so = Now(); } catch { so = false; } }
					return so;
				}
			}
			public float Factor { get { return Is ? More : Less; } }
		}
		static bool NearLand { get { return Kraken.NearIsland() != null; } }
		static bool Rough
		{
			get { string w = GapBehaviours.WeatherNow; return w == "rain" || w == "storm" || w == "waves" || w == "fog" || LightningStrikes.IsStorm; }
		}
		public static readonly Taste
			AtNight = new Taste { Hint = "Bites best at night", Share = 8f / 24f, More = 2.5f, Now = () => NightDanger.IsNight },
			InStorms = new Taste { Hint = "Bites best in storms", Share = 0.175f, More = 2.5f, Now = () => LightningStrikes.IsStorm },
			NearIslands = new Taste { Hint = "Bites best near islands", Share = 0.3f, More = 2.5f, Now = () => NearLand },
			OnOpenSea = new Taste { Hint = "Bites best on the open sea", Share = 0.7f, More = 1.3f, Now = () => !NearLand },
			AtDuskAndDawn = new Taste { Hint = "Bites best at dawn and dusk", Share = 6f / 24f, More = 2.5f, Now = () => { float h = GapBehaviours.Hour; return h >= 3f && h < 6f || h >= 18f && h < 21f; } },
			InRoughWeather = new Taste { Hint = "Bites best in rain and big waves", Share = 0.35f, More = 2f, Now = () => Rough };
		public static readonly Taste[] Tastes = { AtNight, InStorms, NearIslands, OnOpenSea, AtDuskAndDawn, InRoughWeather };
		/// <summary>However well they all bite, at least a fifth of the fish stay Raft's own.</summary>
		public const float Most = 80f;
		/// <summary>Tests: every fish as often as its Chance says, whatever the time and place.</summary>
		internal static bool Even;

		public sealed class Kind
		{
			/// <summary>When it bites best (null: any time).</summary>
			public Taste Likes;
			/// <summary>Percent of the fish caught here and now (before Most).</summary>
			public float ChanceNow { get { return Even || Likes == null ? Chance : Chance * Likes.Factor; } }
			/// <summary>DI_Raw_Name, DI_Cooked_Name; what Raft's fish it is a copy of (its hand, its slots on the grill, its fuel, its place in a cooking pot).</summary>
			public string Name, Label, Base, Text;
			/// <summary>Percent of the catches that are a fish.</summary>
			public float Chance;
			/// <summary>Metres long; how far it is from its middle to its side (of its length).</summary>
			public float Length, Half;
			public float RawFood, Food, Bonus, Water, Cook; public int Bites = 1;
			public bool Common, Large; public Upgrade Raw, Done;
			public string RawName { get { return "DI_Raw_" + Name; } }
			public string DoneName { get { return "DI_Cooked_" + Name; } }
			public string Model { get { return "Fish" + Name; } }
			/// <summary>What the whole of it grilled gives.</summary>
			public float AllFood { get { return Bites * (Food + Bonus); } }
		}

		static Kind Special(string name, string label, string from, float chance, float length, float half, float raw, float food, float cook, string text) { return new Kind { Name = name, Label = label, Base = from, Chance = chance, Length = length, Half = half, RawFood = raw, Food = food, Cook = cook, Text = text }; }
		static Kind Plain(string name, string label, string from, float length, float half, float raw, float food, string text) { Kind k = Special(name, label, from, 3.5f, length, half, raw, food, from == "Raw_Herring" ? 40f : 60f, text); k.Common = true; return k; }
		/// <summary>As big as Raft's salmon or bigger: three places on a grill (one of the large grills), three bites.</summary>
		static Kind Big(string name, string label, float chance, float length, float half, float raw, float food, float bonus, float cook, string text) { Kind k = Set(Special(name, label, "Raw_Salmon", chance, length, half, raw, food, cook, text), 3, bonus, 0f); k.Large = true; return k; }

		// (Raft's own, for comparison: herring and pomfret 20, mackerel and tilapia 35, salmon and catfish 3 bites of 30; raw 12.5, 15 and 20)
		public static readonly Kind[] Kinds =
		{
			Special("ZebraPerch", "Zebra perch", "Raw_Herring", 4f, 0.26f, 0.064f, 15f, 40f, 40f, "A little perch in stripes."),
			Likes(NearIslands, Special("Parrotfish", "Parrotfish", "Raw_Mackerel", 3.5f, 0.44f, 0.076f, 16f, 45f, 65f, "Bright as a parrot, with a beak like one.")),
			Likes(NearIslands, Set(Special("Lionfish", "Red lionfish", "Raw_Mackerel", 3f, 0.40f, 0.072f, 17f, 50f, 70f, "Mind the spines. Under them is one of the best fish there is: two good bites."), 2, 0f, 0f)),
			Likes(InStorms, Set(Special("BluefinTuna", "Bluefin tuna", "Raw_Salmon", 2f, 0.95f, 0.106f, 22f, 50f, 90f, "A big, strong fish that few ever catch. Three large bites."), 3, 10f, 0f)),
			Likes(AtNight, Set(Special("Moonfish", "Moonfish", "Raw_Salmon", 0.1f, 0.62f, 0.114f, 25f, 65f, 110f, "As round and as rare as a full moon on the sea. A feast for whoever catches one."), 3, 40f, 15f)),
			Likes(OnOpenSea, Big("MahiMahi", "Mahi-mahi", 3.5f, 0.90f, 0.054f, 20f, 32f, 0f, 85f, "Blue, green and gold, with a forehead like a wall. Three good bites.")),
			Likes(NearIslands, Big("Grouper", "Grouper", 3.5f, 0.80f, 0.110f, 20f, 35f, 0f, 95f, "A heavy brown fish with a very big mouth. Three good bites.")),
			Likes(AtDuskAndDawn, Big("Barracuda", "Barracuda", 3f, 0.95f, 0.046f, 20f, 30f, 0f, 80f, "Long, silver and all teeth. It looks angry, also when it is grilled. Three good bites.")),
			Likes(AtNight, Big("Swordfish", "Swordfish", 1.5f, 0.95f, 0.082f, 22f, 42f, 5f, 100f, "It comes with its own weapon. Three large bites.")),
			Likes(OnOpenSea, Plain("Sardine", "Sardine", "Raw_Herring", 0.25f, 0.052f, 12f, 21f, "Small and silvery, with a row of dots.")),
			Likes(OnOpenSea, Plain("Anchovy", "Anchovy", "Raw_Herring", 0.20f, 0.040f, 11f, 18f, "The smallest of them all, but better than nothing.")),
			Likes(InRoughWeather, Plain("Cod", "Cod", "Raw_Mackerel", 0.46f, 0.078f, 15f, 34f, "A plain, honest fish with a beard on its chin.")),
			Likes(InRoughWeather, Plain("Haddock", "Haddock", "Raw_Mackerel", 0.43f, 0.062f, 14f, 30f, "Known by the dark thumbprint on its side.")),
			Plain("SeaBass", "Sea bass", "Raw_Mackerel", 0.42f, 0.060f, 15f, 32f, "A grey hunter with a spiny back."),
			Plain("RedSnapper", "Red snapper", "Raw_Mackerel", 0.42f, 0.064f, 15f, 33f, "Red all over, and tasty."),
			Likes(NearIslands, Plain("Flounder", "Flounder", "Raw_Mackerel", 0.40f, 0.046f, 14f, 28f, "Flat as a plate, with both eyes on one side.")),
			Plain("Mullet", "Mullet", "Raw_Mackerel", 0.38f, 0.072f, 13f, 25f, "A striped grey fish that turns up everywhere."),
			Likes(AtDuskAndDawn, Plain("Garfish", "Garfish", "Raw_Mackerel", 0.50f, 0.029f, 13f, 26f, "Long and thin, with a beak full of teeth. More fish than meat.")),
			Plain("Butterfish", "Butterfish", "Raw_Herring", 0.22f, 0.056f, 12f, 23f, "Small and round, and soft as butter when it is grilled."),
		};
		static Kind Likes(Taste when, Kind k) { k.Likes = when; return k; }
		static Kind Set(Kind k, int bites, float bonus, float water) { k.Bites = bites; k.Bonus = bonus; k.Water = water; return k; }

		static List<Upgrade> items;
		public static List<Upgrade> Items { get { return items ?? (items = Defs()); } }

		static List<Upgrade> Defs()
		{
			var raws = new List<Upgrade>(); var dones = new List<Upgrade>(); int special = 0, common = 0, large = 0;
			foreach (Kind k in Kinds)
			{
				Kind f = k; int at = k.Large ? LargeIndex + large++ : k.Common ? CommonIndex + common++ : FirstIndex + special++;
				k.Raw = It(at, k.RawName, k, "Raw " + k.Label.ToLowerInvariant(), k.Model, k.Text + " Grill it for more.");
				k.Done = It(at + (k.Large ? 4 : k.Common ? 10 : 5), k.DoneName, k, "Grilled " + k.Label.ToLowerInvariant(), k.Model + "Cooked", k.Text);
				k.Done.CookedOf = k.Base; k.Done.Uses = k.Bites; k.Raw.Uses = 1;
				k.Raw.Finish = item => { item.settings_cookable = item.settings_cookable.Clone(); Traverse.Create(item.settings_cookable).Field("cookTime").SetValue(f.Cook); Gives(item, f.RawFood, 0f, null); };
				k.Done.Finish = item => Gives(item, f.Food, f.Bonus, f.Water > 0f ? (float?)f.Water : null);
				raws.Add(k.Raw); dones.Add(k.Done);
			}
			return raws.Concat(dones).OrderBy(u => u.Index).ToList();
		}
		static Upgrade It(int index, string name, Kind k, string display, string model, string text)
		{
			return new Upgrade { Index = index, Name = name, BaseName = k.Base, Display = display, Tint = Color.white, ShineColor = Color.white, Icon = model, Model = model, Description = text, Gear = true, Plain = true, CostFactor = 0, OwnCost = "", HideBase = true, Held = o => { } };
		}
		/// <summary>What eating it does (thirst: as Raft's own, unless it has its own).</summary>
		static void Gives(Item_Base item, float food, float bonus, float? water)
		{
			item.settings_consumeable = item.settings_consumeable.Clone(); Traverse t = Traverse.Create(item.settings_consumeable);
			t.Field("hungerYield").SetValue(food); t.Field("bonusHungerYield").SetValue(bonus); if (water.HasValue) t.Field("thirstYield").SetValue(water.Value);
		}

		/// <summary>After all are registered: what a grill makes of each raw one.</summary>
		internal static void Link()
		{
			foreach (Kind k in Kinds)
				if (k.Raw != null && k.Raw.Item != null && k.Done.Item != null) Traverse.Create(k.Raw.Item.settings_cookable).Field("cookingResult").SetValue(new Cost(k.Done.Item, 1));
		}

		public static Kind Of(string item)
		{
			if (item == null || !item.StartsWith("DI_", StringComparison.Ordinal)) return null;
			return Kinds.FirstOrDefault(k => item == k.RawName || item == k.DoneName);
		}
		/// <summary>One of the raw ones.</summary>
		public static Kind RawOf(string item) { Kind k = Of(item); return k != null && item == k.RawName ? k : null; }
		public static IEnumerable<string> RawNames { get { return Items.Where(u => u.Item != null && RawOf(u.Name) != null).Select(u => u.Name); } }
		static void Warn(string text) { Debug.LogWarning("[CUSTOM ISLANDS] [fish] " + text); }

		#region The catch

		static readonly string[] own = { "Raw_Herring", "Raw_Pomfret", "Raw_Mackerel", "Raw_Tilapia", "Raw_Catfish", "Raw_Salmon" };
		/// <summary>One of the six fish of Raft's that the rod catches: only these are ever swapped for a new one.</summary>
		public static bool IsOwn(string item) { return Array.IndexOf(own, item) >= 0; }

		/// <summary>
		/// What this player pulled up, once a catch: when Raft gave one of its own fish, one of ours may be there instead, by its
		/// Chance (and what it likes: more often then, less often else). Junk, trophy fish and what another mod gives stay. picked: a lure or a better rod drew more than once for a
		/// good one: then nothing takes its place that is less food than it (the rare ones are, so their chances are the same).
		/// </summary>
		internal static Item_Base Roll(Item_Base got, bool picked)
		{
			if (got == null || !IsOwn(got.UniqueName) || QuestSteps.FishWanted(got.UniqueName)) return got;
			float all = 0f; foreach (Kind k in Kinds) all += k.ChanceNow;
			float at = UnityEngine.Random.value * 100f * Mathf.Max(1f, all / Most);
			foreach (Kind k in Kinds)
			{
				at -= k.ChanceNow; if (at >= 0f) continue;
				if (k.Raw == null || k.Raw.Item == null || (picked && k.AllFood < FoodOf(got))) return got;
				return k.Raw.Item;
			}
			return got;
		}
		/// <summary>What one of Raft's own gives, grilled.</summary>
		static float FoodOf(Item_Base raw)
		{
			Cost c = raw.settings_cookable != null ? raw.settings_cookable.CookingResult : null; if (c == null || c.item == null || c.item.settings_consumeable == null) return 0f;
			return Mathf.Max(1, c.item.MaxUses) * (c.item.settings_consumeable.HungerYield + c.item.settings_consumeable.BonusHungerYield);
		}

		#endregion

		#region Where it is seen

		/// <summary>In the hand: hung where Raft's own fish is in that hand model.</summary>
		internal static bool InHand(GameObject o, Upgrade u)
		{
			Kind k = Of(u.Name); if (k == null) return false;
			MeshFilter f = FilterOf(o);
			foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
			FishPart.Hang(f != null ? f.transform : o.transform, u.Model, k.Length); return true;
		}
		static MeshFilter FilterOf(GameObject o) { return o.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<GearPart>() == null).OrderByDescending(f => f.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault(); }

		/// <summary>One of ours beside one of Raft's (on a grill, in a pot, on a board), lying as that one does. out: the way its side must look (the
		/// flounder's eyes are on one side); flat: it lies on its side also where Raft's stands on its belly.</summary>
		static GameObject Twin(GameObject like, Kind k, bool done, Vector3 up, bool flat, Transform stand = null)
		{
			if (like == null) return null; MeshFilter f = FilterOf(like); Transform t = f != null ? f.transform : like.transform;
			var go = new GameObject(GearPart.PartName + "_" + k.Model + (done ? "Cooked" : "")) { layer = like.layer }; go.SetActive(false);
			go.transform.SetParent(like.transform.parent, false); go.transform.localPosition = like.transform.localPosition; go.transform.localRotation = like.transform.localRotation; go.transform.localScale = like.transform.localScale;
			Transform p = FishPart.Hang(go.transform, k.Model + (done ? "Cooked" : ""), k.Length).transform;
			if (t != like.transform) { p.position = t.position; p.rotation = t.rotation; float s = t.lossyScale.x / Mathf.Max(0.0001f, Mathf.Abs(go.transform.lossyScale.x)); p.localScale = Vector3.one * (k.Length * Mathf.Abs(s)); }
			float side = Vector3.Dot(p.right, up);
			if (flat) { if (Mathf.Abs(side) < 0.5f) p.rotation = Quaternion.AngleAxis(Vector3.Dot(p.up, up) >= 0f ? 90f : -90f, p.forward) * p.rotation; Rest(p, t, k, up, stand); }
			if (Vector3.Dot(p.right, up) < -0.5f) p.rotation = Quaternion.AngleAxis(180f, p.forward) * p.rotation;
			return go;
		}

		/// <summary>
		/// One on its side lies level and on the grate, not at the height of the middle of Raft's, which stands or leans. The electric grill's grate
		/// is 4 cm under the middle of Raft's salmon, its upper shelf 8 cm, the large grill's 7: the thin ones lie between the two, the thick ones sink in a little.
		/// Raft's lie askew; ours, with their tails spread out, nearly along the grill: the tail of one on the shelf went through the lid.
		/// </summary>
		static void Rest(Transform p, Transform t, Kind k, Vector3 up, Transform stand)
		{
			p.rotation = Quaternion.FromToRotation(p.right * (Vector3.Dot(p.right, up) < 0f ? -1f : 1f), up) * p.rotation;
			if (stand != null)
			{
				Vector3 along = Vector3.ProjectOnPlane(stand.right, up); if (Vector3.Dot(along, p.forward) < 0f) along = -along;
				if (Vector3.Dot(along.normalized, p.forward) > 0.7f) p.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(p.forward, along), 0.75f) * p.rotation;
				else p.position += p.forward * (0.03f * Mathf.Abs(p.lossyScale.x) / k.Length); // (the large grill, narrow: the tail's tips clear of its side and lid)
			}
			float s = Mathf.Abs(p.lossyScale.x); p.position += up * (Vector3.Dot(t.position - p.position, up) + Mathf.Min(k.Half * s - 0.065f * s / k.Length, 0.015f * s / k.Length));
		}

		/// <summary>A grill's slot learns our fish: all that take the one of Raft's they are a copy of.</summary>
		internal static void Grill(CookingSlot slot)
		{
			var list = Traverse.Create(slot).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (list == null || list.Count == 0) return;
			foreach (Kind k in Kinds)
			{
				if (k.Raw == null || k.Raw.Item == null || k.Raw.Base == null || list.Any(c => c != null && c.cookableItem == k.Raw.Item)) continue;
				CookItemConnection like = list.FirstOrDefault(c => c != null && c.cookableItem != null && c.cookableItem.UniqueIndex == k.Raw.Base.UniqueIndex); if (like == null) continue;
				Block stand = slot.GetComponentInParent<Block>(); Transform on = stand != null ? stand.transform : null; Vector3 up = slot.transform.up; bool round = k.Base == "Raw_Salmon"; // (the large ones would stand up to half a metre tall, their fins through an upper shelf)
				list.Add(new CookItemConnection { name = k.RawName, cookableItem = k.Raw.Item, rawItem = Twin(like.rawItem, k, false, up, round, on), cookedItem = Twin(like.cookedItem, k, true, up, round, on) });
			}
		}

		/// <summary>A cooking pot's slot, or a trophy board: whatever shows the fish it holds out of a list.</summary>
		internal static void Shows(ItemObjectEnabler shows, Vector3 to)
		{
			if (shows == null) return; Traverse field = Traverse.Create(shows).Field("itemConnections"); ItemModelConnection[] has = field.GetValue<ItemModelConnection[]>(); if (has == null || has.Length == 0) return;
			List<ItemModelConnection> more = null;
			foreach (Kind k in Kinds)
			{
				if (k.Raw == null || k.Raw.Item == null || k.Raw.Base == null || has.Any(c => c != null && c.item != null && c.item.UniqueIndex == k.Raw.Item.UniqueIndex)) continue;
				ItemModelConnection like = has.FirstOrDefault(c => c != null && c.item != null && c.model != null && c.item.UniqueIndex == k.Raw.Base.UniqueIndex); if (like == null) continue;
				if (more == null) more = has.ToList(); more.Add(new ItemModelConnection { item = k.Raw.Item, model = Twin(like.model, k, false, to, false) });
			}
			if (more != null) field.SetValue(more.ToArray());
		}

		/// <summary>In an animal's tray: laid on its side, no longer than size. (Its model may still be on its way.)</summary>
		internal static bool Lay(Transform on, Item_Base item, float size)
		{
			Kind k = item != null ? Of(item.UniqueName) : null; if (k == null) return false;
			float s = Mathf.Min(size, k.Length); var root = new GameObject("Model"); root.transform.SetParent(on, false);
			FishPart p = FishPart.Hang(root.transform, item.UniqueName == k.RawName ? k.Model : k.Model + "Cooked", s);
			p.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); p.transform.localPosition = new Vector3(0f, k.Half * s + 0.004f, 0.08f * s); return true;
		}

		#endregion

		#region Fuel and recipes

		/// <summary>A biofuel extractor that takes a fish of Raft's takes ours that are copies of it.</summary>
		internal static void Tank(Tank tank)
		{
			var takes = Traverse.Create(tank).Field("acceptableTypes").GetValue<List<Item_Base>>(); if (takes == null || takes.Count == 0) return;
			foreach (Kind k in Kinds) if (k.Raw != null && k.Raw.Item != null && k.Raw.Base != null && takes.Contains(k.Raw.Base) && !takes.Contains(k.Raw.Item)) takes.Add(k.Raw.Item);
		}
		static readonly Dictionary<string, SO_FuelValue> fuels = new Dictionary<string, SO_FuelValue>();
		/// <summary>The fuel in one of ours: as much as in the one it is a copy of.</summary>
		internal static SO_FuelValue Fuel(Item_Base item, FuelValue_FiltrationType kind)
		{
			Kind k = item != null ? RawOf(item.UniqueName) : null; if (k == null || k.Raw.Base == null) return null; string key = k.Name + (int)kind; SO_FuelValue v;
			if (fuels.TryGetValue(key, out v) && v != null) return v;
			SO_FuelValue like = LiquidFuelManager.GetFilteredFuelValueSoFromItem(k.Raw.Base, kind); if (like == null) return null;
			v = UnityEngine.Object.Instantiate(like); v.name = like.name + "_" + k.Name; v.itemType = item; fuels[key] = v; return v;
		}

		/// <summary>In a cooking pot each of ours stands for the one it is a copy of (as small: a herring, middling: a mackerel, big: a salmon).</summary>
		internal static Item_Base[] InPot(Item_Base[] pot)
		{
			if (pot == null || !pot.Any(i => i != null && RawOf(i.UniqueName) != null)) return pot;
			return pot.Select(i => { Kind k = i != null ? RawOf(i.UniqueName) : null; return k != null && k.Raw.Base != null ? k.Raw.Base : i; }).ToArray();
		}

		#endregion

		internal static void Safe(string what, Action a) { try { a(); } catch (Exception e) { Warn(what + ": " + e.Message); } }
	}

	/// <summary>A place where one of the new fish is seen: its model is read when it is looked at the first time, not before (thirty of them for every grill would be much).</summary>
	public sealed class FishPart : MonoBehaviour
	{
		public string Model;

		public static FishPart Hang(Transform on, string model, float size)
		{
			var go = new GameObject("DI_Fish") { layer = on.gameObject.layer }; go.SetActive(false); go.transform.SetParent(on, false); go.transform.localScale = Vector3.one * size;
			var p = go.AddComponent<FishPart>(); p.Model = model; go.SetActive(true); return p;
		}
		void OnEnable()
		{
			if (string.IsNullOrEmpty(Model) || GetComponentInChildren<GearPart>(true) != null) return;
			GearPart.Hang(transform, Model, null, null);
			if (Model.StartsWith("Fish", StringComparison.Ordinal) && !Model.EndsWith("Cooked", StringComparison.Ordinal)) MonsterLooks.Want(Model + "Cooked"); // (raw on a grill: the other one is next)
		}
	}

	[HarmonyPatch(typeof(CookingSlot), "Awake")]
	static class NewFishGrill { static void Prefix(CookingSlot __instance) { NewFish.Safe("a grill", () => NewFish.Grill(__instance)); } }

	[HarmonyPatch(typeof(CookingTable_Slot), "Initialize")]
	static class NewFishPot { static void Prefix(CookingTable_Slot __instance) { NewFish.Safe("a cooking pot", () => NewFish.Shows(Traverse.Create(__instance).Field("objectEnabler").GetValue<ItemObjectEnabler>(), __instance.transform.up)); } }

	/// <summary>(Not for our own dishes: those ask for the very fish.)</summary>
	[HarmonyPatch(typeof(SO_CookingTable_Recipe), "DoesIngredientsCompleteRecipe")]
	static class NewFishRecipe { static void Prefix(SO_CookingTable_Recipe __instance, ref Item_Base[] __0) { try { if (FishDishes.Of(__instance) == null) __0 = NewFish.InPot(__0); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [fish] a recipe: " + e.Message); } } }

	[HarmonyPatch(typeof(Tank), "OnBlockPlacedInterface")]
	static class NewFishTank { static void Prefix(Tank __instance) { NewFish.Safe("a tank", () => NewFish.Tank(__instance)); } }

	[HarmonyPatch(typeof(LiquidFuelManager), "GetFilteredFuelValueSoFromItem")]
	static class NewFishFuel
	{
		static void Postfix(Item_Base __0, FuelValue_FiltrationType __1, ref SO_FuelValue __result)
		{
			if (__result != null || __0 == null) return;
			try { __result = NewFish.Fuel(__0, __1); } catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] [fish] fuel: " + e.Message); }
		}
	}
}
