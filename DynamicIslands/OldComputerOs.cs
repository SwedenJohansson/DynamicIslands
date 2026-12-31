using System;
using System.Collections.Generic;
using System.Linq;

namespace DynamicIslands.Editor
{
	public enum PcKey { Left, Right, Up, Down, Home, End, PageUp, PageDown, Delete, Back, Enter, Tab, Undo, Redo, Save, Open, New, Copy, Cut, Paste, All, WordLeft, WordRight, Top, Bottom, F2 }
	public enum PcSound { Start, Stop, Click, Ding, Boom, Eat, Card, Win, Lose, Splash, Knock, Pop, Row, Jump, Growl }

	/// <summary>What the old computer asks of the world round it: the window in the game, or the offline check.</summary>
	public interface IPcHost
	{
		/// <summary>The game's time, "13:05".</summary>
		string Clock { get; }
		/// <summary>Who sits at it.</summary>
		string Player { get; }
		/// <summary>What there is to know about the raft: an icon (PcArt), what it is, how much.</summary>
		List<string[]> Facts();
		void Sound(PcSound s);
		/// <summary>A part of what it keeps has changed (PcData.Text): to be saved and told to the others.</summary>
		void Changed(string part);
		/// <summary>A result for one of the lists: already in the data here; the host puts it in for everyone.</summary>
		void Scored(string board, int value);
		/// <summary>The clipboard: what lies on it, and something to put there.</summary>
		string Pasted();
		void Copied(string text);
		/// <summary>What a program keeps for the whole world, the same on every computer and for every player (key: up to 12 small letters and figures; "" when there is nothing).</summary>
		string Kept(string key);
		/// <summary>Keeps it (up to PcData.KeptMost letters): saved with the world, told to everyone (PcWindow.Reread).</summary>
		void Keep(string key, string text);
		/// <summary>A word (up to 1,000 letters) from a program to the same program on every other computer that is on (PcWindow.Heard), by way of the host.</summary>
		void Tell(string program, string text);
		/// <summary>Switched off: the window closes and its screen goes dark.</summary>
		void SwitchedOff();
	}

	public sealed class PcItem { public string Text, Icon, Key; public Action Do; public bool Ticked, Off, Line; public PcItem() { } public PcItem(string text, Action act, string key = null, bool ticked = false, bool off = false) { Text = text; Do = act; Key = key; Ticked = ticked; Off = off; } }
	public sealed class PcMenu { public string Name; public Func<List<PcItem>> Items; public PcMenu(string name, Func<List<PcItem>> items) { Name = name; Items = items; } }

	/// <summary>A program in its window. (0, 0) is the upper left corner of what is its own, under title and menus.</summary>
	public abstract class PcWindow
	{
		internal PcOs Os; public string Title = "", Icon = "logo"; public int X, Y, W = 200, H = 120; public bool Small, Closed, CanShrink = true;
		/// <summary>The window it belongs to, which waits until this one is closed.</summary>
		public PcWindow Over; /// <summary>It as it was drawn last (PcOs.Paint), whether that is out of date, and where and how it was shown.</summary>
		internal PcScreen Kept; internal bool Old = true, LitThen, Under; internal int ShownX, ShownY;
		public readonly List<PcMenu> Menus = new List<PcMenu>();
		public bool Front { get { return Os != null && Os.Front == this; } }
		public const int Edge = 3, Bar = 18; public int MenuH { get { return Menus.Count > 0 ? 17 : 0; } }
		public int OuterW { get { return W + 2 * Edge; } }
		public int OuterH { get { return H + 2 * Edge + Bar + MenuH; } }
		public abstract void Draw(PcScreen g);
		public virtual void Down(int x, int y, int button, bool twice) { }
		public virtual void Move(int x, int y) { }
		public virtual void Up(int x, int y, int button) { }
		public virtual void Wheel(int by) { }
		public virtual void Press(PcKey k) { }
		public virtual void Type(char c) { }
		/// <summary>True: it looks different now.</summary>
		public virtual bool Tick(float dt) { return false; }
		public virtual void Closing() { }
		/// <summary>The player steps away: what isn't saved yet and can be, is.</summary>
		public virtual void Left() { }
		/// <summary>What the computer or the world keeps has changed.</summary>
		public virtual void Reread() { }
		/// <summary>A word from another player's computer (IPcHost.Tell).</summary>
		public virtual void Heard(string program, string from, string text) { }
		/// <summary>About to be closed by its cross: true when it asks something first (it closes itself afterwards).</summary>
		public virtual bool Asks() { return false; }
		/// <summary>The hand over this place: null an arrow, "text", "cross", "none" (the program draws its own).</summary>
		public virtual string Hand(int x, int y) { return null; }
		/// <summary>A document that is dropped on it goes to this place of the disk; -1: it takes none.</summary>
		public virtual int Takes { get { return -1; } }
		/// <summary>No screen saver while this is on; and time goes on for it behind one.</summary>
		public virtual bool StaysUp { get { return false; } } public virtual bool Restless { get { return false; } }
	}

	/// <summary>A question or a word, with its buttons.</summary>
	public sealed class PcMessage : PcWindow
	{
		readonly List<string> lines; readonly PcItem[] buttons; readonly string sign; int held = -1; const int BW = 74, BH = 21;
		public PcMessage(string title, string sign, string text, params PcItem[] buttons)
		{
			Title = title; Icon = sign; this.sign = sign; CanShrink = false; lines = PcFont.Lines(text, 250); this.buttons = buttons.Length > 0 ? buttons : new[] { new PcItem("OK", null) };
			W = Math.Max(Math.Max(170, 60 + lines.Max(l => PcFont.Wide(l))), this.buttons.Length * (BW + 8) + 20); H = Math.Max(40, lines.Count * 13 + 14) + BH + 18;
		}
		int At(int i) { return (W - buttons.Length * (BW + 8) + 8) / 2 + i * (BW + 8); }
		public override void Draw(PcScreen g)
		{
			g.Draw(PcArt.Icon(sign), 11, 10); int y = lines.Count == 1 ? 22 : 12; foreach (string l in lines) { g.Text(54, y, l); y += 13; }
			for (int i = 0; i < buttons.Length; i++) PcOs.Button(g, At(i), H - BH - 9, BW, BH, buttons[i].Text, held == i, i == 0);
		}
		int Hit(int x, int y) { for (int i = 0; i < buttons.Length; i++) if (x >= At(i) && x < At(i) + BW && y >= H - BH - 9 && y < H - 9) return i; return -1; }
		public override void Down(int x, int y, int b, bool twice) { held = Hit(x, y); }
		public override void Up(int x, int y, int b) { int h = held; held = -1; if (h >= 0 && Hit(x, y) == h) Choose(h); }
		public override void Press(PcKey k) { if (k == PcKey.Enter) Choose(0); }
		void Choose(int i) { Action a = buttons[i].Do; Os.Close(this); if (a != null) a(); }
	}

	/// <summary>
	/// The desktop of the old computer, "Drift 95": icons, windows that lie over each other, menus, a start button and a clock, its start and its end.
	/// Told the mouse, the keys and the time; draws everything again, back to front, when something has changed (Tick says so). No call into Unity.
	/// </summary>
	public sealed class PcOs
	{
		public const int W = 640, H = 480, TaskH = 26, DeskH = H - TaskH;
		public const string Name = "Drift 95";
		static bool warm;
		/// <summary>Has every method of the computer compiled beforehand (on another thread, once): else the first look at each program costs a long frame.</summary>
		public static void WarmUp() { if (warm) return; warm = true; try { new System.Threading.Thread(() => { try { PcTunes.Prepare(); Warm(); } catch (Exception) { } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "CI_OldComputer" }.Start(); } catch (Exception) { } }
		internal static void Warm()
		{
			Type[] all; try { all = typeof(PcOs).Assembly.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException e) { all = e.Types; }
			foreach (Type t in all)
			{
				if (t == null || t.Namespace != typeof(PcOs).Namespace) continue; Type top = t; while (top.DeclaringType != null) top = top.DeclaringType; if (!top.Name.StartsWith("Pc", StringComparison.Ordinal) || t.ContainsGenericParameters) continue;
				const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
				foreach (System.Reflection.MethodBase m in t.GetMethods(own).Cast<System.Reflection.MethodBase>().Concat(t.GetConstructors(own))) if (!m.IsAbstract && !m.ContainsGenericParameters) try { m.MethodHandle.GetFunctionPointer(); } catch (Exception) { }
			}
		}
		public enum Show { Starting, Desk, Resting, Ended }

		/// <summary>Its number on the wire (PcNear), another one each time it is switched on.</summary>
		public readonly int Token; public readonly PcNear Near; /// <summary>The arrow keys that are held down now: left, right, up, down (told by the host).</summary>
		public readonly bool[] Held = new bool[4];
		public readonly IPcHost Host; public readonly PcScreen Screen = new PcScreen(W, H); public PcData Data; public readonly Random Chance;
		public Show Now { get; private set; }
		public readonly List<PcWindow> Windows = new List<PcWindow>();
		/// <summary>The window the keys go to; none when the desktop was clicked.</summary>
		public PcWindow Front { get { if (onDesk) return null; for (int i = Windows.Count - 1; i >= 0; i--) if (!Windows[i].Small) return Windows[i]; return null; } }
		/// <summary>The shift key is held down (told by the host).</summary>
		public bool Shift;
		public int MouseX = W / 2, MouseY = H / 2;

		readonly PcShelf desk; bool onDesk = true; int cascade; float since, idle, clicked = -9f, time; int clickX, clickY; bool dirty = true, moved, deskOld = true; float painted; string clock = "";
		PcWindow drag, held; int dragX, dragY; int pushed = -1; // (pushed: 0 close, 1 shrink, 2 start)
		List<PcItem> menu; int menuX, menuY, menuW, menuAt = -1; PcWindow menuOf; int menuNo = -1; bool start; PcSaver stars; PcGull gull;

		public PcOs(IPcHost host, PcData data, int seed)
		{
			Host = host; Data = data; Chance = new Random(seed); Token = Chance.Next(100000, 999999); Near = new PcNear(this); Now = Show.Starting;
			desk = new PcShelf(this, null) { Things = () => PcShelves.Desktop(this) };
		}

		/// <summary>Anything may look different: all is drawn anew, what is in front at once, the rest as there is time for it.</summary>
		public void Dirty() { dirty = true; }
		/// <summary>What this one does with the mouse or a key changes itself alone, unless a document or a window came, went or was changed.</summary>
		void Only(PcWindow w, Action act) { bool was = dirty; int version = Data.Version, n = Windows.Count; PcWindow front = Front; dirty = false; act(); if (version != Data.Version || n != Windows.Count || front != Front || Now != Show.Desk) dirty = true; else if (dirty) { if (w != null) w.Old = true; else { deskOld = true; moved = true; } dirty = was; } else dirty = was; }
		internal string Taken { get { return gull != null ? gull.Has : null; } } string takenThen;
		public void CallGull() { if (gull == null) gull = new PcGull(this); else gull.Shoo(true); }
		internal void Show2(PcWindow w) { w.Small = false; Raise(w); }

		#region Windows

		/// <summary>Opens a program (PcShelves.Program); one that is open already comes to the front.</summary>
		public PcWindow Open(string what) { PcWindow n = PcShelves.Program(this, what); if (n == null) return null; PcWindow w = n is PcDocument ? null : Windows.FirstOrDefault(x => x.GetType() == n.GetType() && x.Title == n.Title && x.Over == null); if (w == null) return Open(n); w.Small = false; Raise(w); return w; }
		/// <summary>Opens a document, or shows it when it is open.</summary>
		public PcWindow Open(PcFile f) { PcDocument d = Windows.OfType<PcDocument>().FirstOrDefault(x => x.Id == f.Id); if (d != null) { d.Small = false; Raise(d); return d; } d = f.Picture ? (PcDocument)new PcPaint() : new PcNotepad(); Open(d); d.Load(f); return d; }

		/// <summary>The hourglass runs for a moment, then it happens.</summary>
		public void Soon(Action a, float wait = .28f) { if (soon != null) return; soon = a; busy = wait; }
		Action soon; float busy; public bool Busy { get { return busy > 0f; } }
		public void Heard(string program, string from, string text) { if (program == PcNear.Key) { if (Now == Show.Desk || Now == Show.Resting) Near.Heard(from, text); dirty = true; return; } foreach (PcWindow w in Windows.ToList()) w.Heard(program, from, text); dirty = true; }

		public PcWindow Open(PcWindow w, PcWindow over = null)
		{
			w.Os = this; w.Over = over;
			if (over != null) { w.X = over.X + (over.OuterW - w.OuterW) / 2; w.Y = over.Y + (over.OuterH - w.OuterH) / 2; }
			else if (w is PcMessage) { w.X = (W - w.OuterW) / 2; w.Y = (DeskH - w.OuterH) / 2; }
			else { w.X = Math.Min(92 + cascade * 18, W - w.OuterW - 4); w.Y = Math.Min(14 + cascade * 18, DeskH - w.OuterH - 4); cascade = (cascade + 1) % 5; }
			w.X = Math.Max(0, Math.Min(w.X, W - w.OuterW)); w.Y = Math.Max(0, Math.Min(w.Y, DeskH - w.OuterH)); Windows.Add(w); onDesk = false; dirty = true; return w;
		}
		public void Say(PcWindow over, string title, string sign, string text, params PcItem[] buttons) { Host.Sound(PcSound.Ding); Open(new PcMessage(title, sign, text, buttons), over); }
		public void Close(PcWindow w)
		{
			if (w.Closed) return; foreach (PcWindow c in Windows.Where(x => x.Over == w).ToList()) Close(c); w.Closed = true; w.Closing(); Windows.Remove(w); if (drag == w) drag = null; if (held == w) held = null; if (menuOf == w) Shut(); w.Kept = null; dirty = true;
		}
		/// <summary>Its cross, or Close in its menu: it may ask first.</summary>
		public void AskClose(PcWindow w) { if (!w.Closed && !w.Asks()) Close(w); }
		PcWindow Topmost(PcWindow w) { PcWindow t; while ((t = Windows.LastOrDefault(x => x.Over == w)) != null) w = t; return w; }
		void Raise(PcWindow w) { var line = new List<PcWindow>(); for (PcWindow x = w; x != null; x = x.Over) line.Insert(0, x); foreach (PcWindow x in line) { Windows.Remove(x); Windows.Add(x); } PcWindow top = Topmost(w); if (top != w) Raise(top); onDesk = false; dirty = true; }
		/// <summary>The player steps away from it: nothing half done is lost.</summary>
		public void Leave() { Shut(); held = drag = null; carry = null; heldDesk = false; pushed = -1; busy = 0f; soon = null; Shift = false; Array.Clear(Held, 0, 4); Near.Bye(); foreach (PcWindow w in Windows.ToList()) w.Left(); }
		public void Reread() { foreach (PcWindow w in Windows.ToList()) w.Reread(); dirty = true; }
		/// <summary>The Esc key: an open menu or question first. True: that was all it did.</summary>
		public bool Escape()
		{
			if (Now == Show.Resting) { Awake(); return true; } if (Now != Show.Desk) return false; if (menu != null) { Shut(); return true; } if (carry != null) { carry = null; dirty = true; return true; }
			PcWindow f = Windows.LastOrDefault(w => !w.Small); if (f == null || f.Over == null && !(f is PcMessage)) return false; Close(f); return true;
		}

		#region The disk

		/// <summary>A document goes on the disk. False: there is no room, and the player was told.</summary>
		public bool Store(PcFile f, PcWindow by) { string no = Data.NoRoom(f); if (no != null) { Say(by, "Disk full", "disk", no); return false; } Data.Put(f); Changed(f.Id); return true; }
		void Changed(int id) { Host.Changed("f" + id); Reread(); }
		/// <summary>To the desktop, My documents or the bin.</summary>
		public void Move(PcFile f, int place) { if (f.Place == place) return; f = f.Copy(); if (place == PcFile.Bin) f.From = f.Place; f.Name = Data.Free(place, f.Name, f.Id); f.Place = place; Data.Put(f); Data.Spots.Remove("f" + f.Id); Changed(f.Id); }
		public void Erase(IEnumerable<PcFile> all) { foreach (PcFile f in all.ToList()) { Data.Files.Remove(f.Id); Data.Version++; if (Data.Set.Own == f.Id) { Data.Set.Own = 0; Host.Changed("c"); } Data.Spots.Remove("f" + f.Id); Host.Changed("f" + f.Id); } Reread(); }
		public void SetChanged() { Data.Version++; Host.Changed("c"); dirty = true; }

		#endregion

		/// <summary>Straight to the desktop (it was on already; tests).</summary>
		public void Awake() { if (Now == Show.Starting || Now == Show.Resting) { Now = Show.Desk; idle = 0f; dirty = true; } }

		#endregion

		#region The mouse

		int ButtonX(PcWindow w, int n) { return w.X + w.OuterW - PcWindow.Edge - 2 - 15 * (n + 1) - n; }
		int ButtonAt(PcWindow w, int x, int y) { if (y < w.Y + PcWindow.Edge + 2 || y >= w.Y + PcWindow.Edge + 15) return -1; for (int n = 0; n < (w.CanShrink ? 2 : 1); n++) if (x >= ButtonX(w, n) && x < ButtonX(w, n) + 15) return n; return -1; }
		PcWindow Under(int x, int y) { for (int i = Windows.Count - 1; i >= 0; i--) { PcWindow w = Windows[i]; if (!w.Small && x >= w.X && y >= w.Y && x < w.X + w.OuterW && y < w.Y + w.OuterH) return w; } return null; }
		static int OwnX(PcWindow w, int x) { return x - w.X - PcWindow.Edge; }
		static int OwnY(PcWindow w, int y) { return y - w.Y - PcWindow.Edge - PcWindow.Bar - w.MenuH; }

		/// <summary>True: this only woke it up.</summary>
		bool Woken() { idle = 0f; if (Now == Show.Resting) { Now = Show.Desk; dirty = true; return true; } if (Now == Show.Starting) { since = 99f; return true; } if (Now == Show.Ended) { Host.SwitchedOff(); return true; } return false; }

		/// <summary>button: 0 left, 1 right, 2 middle.</summary>
		public void MouseDown(int x, int y, int button)
		{
			MouseX = x; MouseY = y; if (Woken()) return; dirty = true;
			bool twice = button == 0 && time - clicked < .42f && Math.Abs(x - clickX) < 5 && Math.Abs(y - clickY) < 5; clicked = button == 0 && !twice ? time : -9f; clickX = x; clickY = y;
			if (menu != null) { int at = MenuHit(x, y); if (at >= 0) { menuAt = at; return; } bool wasStart = start; PcWindow of = menuOf; int no = menuNo; Shut(); if (wasStart && OnStart(x, y)) return; if (of != null && Under(x, y) == of && MenuNoAt(of, x, y) == no) return; }
			if (y >= DeskH) { if (button == 0) TaskDown(x, y); return; }
			if (gull != null && gull.On(x, y)) { gull.Shoo(true); return; }
			PcWindow w = Under(x, y);
			if (w == null)
			{
				onDesk = true; heldDesk = true; desk.Down(x, y, button, twice); return;
			}
			PcWindow top = Topmost(w); if (top != w) { Host.Sound(PcSound.Ding); Raise(top); return; }
			if (Front != w) { Raise(w); twice = false; } onDesk = false;
			int b = ButtonAt(w, x, y); if (b >= 0) { if (button == 0) { pushed = b; held = w; } return; }
			int no2 = MenuNoAt(w, x, y); if (no2 >= 0) { if (button == 0) Pull(w, no2); return; }
			int cx = OwnX(w, x), cy = OwnY(w, y);
			if (y < w.Y + PcWindow.Edge + PcWindow.Bar) { if (button == 0) { drag = w; dragX = x - w.X; dragY = y - w.Y; } return; }
			if (cx < 0 || cy < 0 || cx >= w.W || cy >= w.H) return; held = w; w.Down(cx, cy, button, twice);
		}

		public void MouseMove(int x, int y)
		{
			if (x == MouseX && y == MouseY) return; if (Now == Show.Resting && Math.Abs(x - MouseX) + Math.Abs(y - MouseY) < 4) return; MouseX = x; MouseY = y; idle = 0f; if (Now == Show.Resting) { Now = Show.Desk; dirty = true; return; } if (Now != Show.Desk) return;
			if (menu != null) { if (carry != null) moved = true; int at = MenuHit(x, y); if (at != menuAt && (at >= 0 || !start)) { menuAt = at; moved = true; } if (menuOf != null) { int no = MenuNoAt(menuOf, x, y); if (no >= 0 && no != menuNo) Pull(menuOf, no); } return; }
			if (carry != null) { moved = true; return; } if (heldDesk) { Only(null, () => desk.Move(x, y)); return; }
			if (drag != null) { drag.X = Math.Max(30 - drag.OuterW, Math.Min(x - dragX, W - 30)); drag.Y = Math.Max(0, Math.Min(y - dragY, DeskH - 14)); moved = true; return; }
			if (pushed >= 0) { if (held != null) held.Old = true; return; }
			PcWindow w = held ?? Under(x, y); if (w != null && Topmost(w) == w) Only(w, () => w.Move(OwnX(w, x), OwnY(w, y)));
		}

		public void MouseUp(int x, int y, int button)
		{
			MouseX = x; MouseY = y; if (Now != Show.Desk) return; dirty = true; if (carry != null) { if (button == 0) Dropped(x, y); return; } if (heldDesk) { heldDesk = false; if (menu == null) return; } if (drag != null) { if (button == 0) drag = null; return; }
			if (menu != null) { int at = MenuHit(x, y); if (at >= 0 && at == menuAt && !menu[at].Line && !menu[at].Off) { Action a = menu[at].Do; Shut(); Host.Sound(PcSound.Click); if (a != null) a(); } return; }
			if (pushed >= 0 && held != null) { PcWindow w = held; int p = pushed; pushed = -1; held = null; if (ButtonAt(w, x, y) == p) { Host.Sound(PcSound.Click); if (p == 0) AskClose(w); else { w.Small = true; } } return; }
			pushed = -1; if (held != null) { PcWindow w = held; if (button == 0) held = null; w.Up(OwnX(w, x), OwnY(w, y), button); }
		}
		public void MouseWheel(int by) { if (Now == Show.Resting) { Awake(); return; } idle = 0f; PcWindow w = Under(MouseX, MouseY); if (Now == Show.Desk && menu == null && w != null && Topmost(w) == w) Only(w, () => { w.Wheel(by); dirty = true; }); }

		#endregion

		#region Carried from one place to another

		PcThing carry; int carryX, carryY; bool heldDesk;
		/// <summary>An icon is picked up (PcShelf); dx, dy: where on it the hand is.</summary>
		public void Carry(PcThing t, int dx, int dy) { carry = t; carryX = dx; carryY = dy; held = null; heldDesk = false; dirty = true; }
		void Dropped(int x, int y)
		{
			PcThing t = carry; carry = null; dirty = true; PcWindow w = Under(x, y); if (y >= DeskH) return;
			if (w != null) { int p = Topmost(w) == w ? w.Takes : -1; if (p >= 0 && t.File != null) { if (t.File.Place != p) { Move(t.File, p); Host.Sound(PcSound.Card); } } else if (t.From != w) Host.Sound(PcSound.Ding); return; }
			PcThing on = desk.At(x, y);
			if (on != null && on.Key != t.Key && on.Drop >= 0) { if (t.File != null) { if (t.File.Place != on.Drop) { Move(t.File, on.Drop); Host.Sound(PcSound.Card); } } else if (on.Drop == PcFile.Bin) Say(null, "Recycle Bin", "shark", "The shark sniffs at \"" + t.Label + "\" and turns away. It stays where it was."); return; }
			if (t.File == null && t.From != null) return; if (t.File != null && t.File.Place != PcFile.Desktop) Move(t.File, PcFile.Desktop);
			Data.Spots[t.Key] = new[] { Math.Max(0, Math.Min(x - carryX, W - PcShelf.CellW)), Math.Max(0, Math.Min(y - carryY, DeskH - PcShelf.CellH)) }; Data.Version++; Host.Changed("i"); Reread();
		}
		public void Tidy() { Data.Spots.Clear(); Data.Version++; Host.Changed("i"); Reread(); }

		#endregion

		#region The keys

		public void Press(PcKey k) { if (Woken()) return; if (menu != null) { Shut(); return; } PcWindow f = Front; Only(f, () => { dirty = true; if (f != null) f.Press(k); else desk.Press(k); }); }
		public void Type(char c) { if (Woken()) return; if (menu != null) { Shut(); return; } PcWindow f = Front; if (f != null) Only(f, () => { dirty = true; f.Type(c); }); }

		#endregion

		#region Menus and the task bar

		/// <summary>The menu of the right button.</summary>
		public void Popup(List<PcItem> items) { Drop(items, MouseX, MouseY); held = null; heldDesk = false; }
		static int NameW(PcMenu m) { return PcFont.Wide(m.Name) + 12; }
		int MenuNoAt(PcWindow w, int x, int y) { if (w.Menus.Count == 0) return -1; int my = w.Y + PcWindow.Edge + PcWindow.Bar; if (y < my || y >= my + w.MenuH) return -1; int mx = w.X + PcWindow.Edge + 1; for (int i = 0; i < w.Menus.Count; i++) { int n = NameW(w.Menus[i]); if (x >= mx && x < mx + n) return i; mx += n; } return -1; }
		void Pull(PcWindow w, int no) { int mx = w.X + PcWindow.Edge + 1; for (int i = 0; i < no; i++) mx += NameW(w.Menus[i]); Drop(w.Menus[no].Items(), mx, w.Y + PcWindow.Edge + PcWindow.Bar + w.MenuH - 1); menuOf = w; menuNo = no; }
		void Drop(List<PcItem> items, int x, int y) { Shut(); menu = items; menuW = Math.Max(90, items.Where(i => !i.Line).Max(i => PcFont.Wide(i.Text) + (i.Key != null ? PcFont.Wide(i.Key) + 16 : 0)) + 34); menuX = Math.Min(x, W - menuW); menuY = Math.Min(y, DeskH - MenuTall()); dirty = true; }
		int RowH(PcItem i) { return i.Line ? 7 : start ? 22 : 16; }
		int MenuTall() { int h = 6; foreach (PcItem i in menu) h += RowH(i); return h; }
		int Strip { get { return start ? 22 : 0; } }
		int MenuHit(int x, int y) { if (x < menuX + Strip || x >= menuX + menuW || y < menuY + 3) return -1; int at = menuY + 3; for (int i = 0; i < menu.Count; i++) { at += RowH(menu[i]); if (y < at) return i; } return -1; }
		void Shut() { menu = null; menuOf = null; menuNo = -1; menuAt = -1; start = false; dirty = true; }
		static bool OnStart(int x, int y) { return y >= DeskH + 3 && x >= 2 && x < 62; }

		List<PcWindow> Tasks { get { return Windows.Where(w => w.Over == null).OrderBy(w => born.IndexOf(w)).ToList(); } }
		readonly List<PcWindow> born = new List<PcWindow>();
		int TaskW(int n) { return n == 0 ? 0 : Math.Min(120, (W - 68 - 78) / n); }
		/// <summary>Letters nobody has read yet, and whether the one on the task bar is lit now (0: none).</summary>
		int Letters { get { if (time > lettersAt) { lettersAt = time + .4f; string k = Host.Kept(PcMail.Key); unread = k != null && k.Length > 0 && PcMail.Unread(k, PcData.Name(Host.Player)) > 0; } return !unread ? 0 : time % 1.1f < .75f ? 2 : 1; } } int letters; float lettersAt = -1f; bool unread;
		void TaskDown(int x, int y)
		{
			if (OnStart(x, y)) { Host.Sound(PcSound.Click); OpenStart(); return; } if (x >= W - 76 && x < W - 53 && Letters > 0) { Host.Sound(PcSound.Click); PcPost post = (PcPost)Open("post"); string me = PcData.Name(Host.Player); PcMail.Letter l = PcMail.All(Host.Kept(PcMail.Key)).FirstOrDefault(m => m.Unread(me)); if (l != null) post.Show(l.Id); return; }
			List<PcWindow> t = Tasks; int tw = TaskW(t.Count); int i = tw > 0 && x >= 68 ? (x - 68) / tw : -1; if (i < 0 || i >= t.Count) return; PcWindow w = t[i]; if (!w.Small && (Front == w || Front == Topmost(w))) { if (w.CanShrink && Topmost(w) == w) w.Small = true; } else { w.Small = false; Raise(w); }
		}
		public void OpenStart()
		{
			Shut(); Func<string, string, string, PcItem> it = (text, icon, what) => new PcItem(text, () => Soon(() => Open(what))) { Icon = icon };
			var l = new List<PcItem> { it("Paint", "paint", "paint"), it("Notepad", "notes", "notepad"), it("Mines", "mines", "mines"), it("Snake", "snake", "snake"), it("Patience", "cards", "cards"), it("Olga's Locks", "locks", "locks"), it("More games", "games", "games"), new PcItem { Line = true }, it("My Documents", "docs", "docs"), it("Post", "post", "post"), it("Next door", "near", "near"), it("Deck radio", "radio", "radio"), it("My Raft", "raft", "raft"), it("Best results", "scores", "scores"), new PcItem { Line = true }, it("Control panel", "panel", "panel"), new PcItem("Starry night", Rest) { Icon = "saver" }, it("About " + Name, "about", "about"), new PcItem { Line = true }, new PcItem("Shut down...", AskEnd) { Icon = "off" } };
			start = true; menu = l; menuW = 172; menuX = 2; menuY = DeskH + 2 - MenuTall();
		}
		void AskEnd() { Open(new PcMessage("Shut down", "off", "Do you want to switch the computer off? A half finished game is gone then; what you have written and painted is kept.", new PcItem("Shut down", End), new PcItem("Restart", Restart), new PcItem("Cancel", null))); }
		public void End() { foreach (PcWindow w in Windows.ToList()) w.Left(); Windows.Clear(); onDesk = true; Now = Show.Ended; since = 0f; Host.Sound(PcSound.Stop); dirty = true; }
		void Restart() { foreach (PcWindow w in Windows.ToList()) w.Left(); Windows.Clear(); born.Clear(); onDesk = true; Now = Show.Starting; since = 0f; dirty = true; }
		public void Rest() { Shut(); Now = Show.Resting; stars = PcSaver.Make(Data.Set.Saver, Chance); dirty = true; }

		#endregion

		#region Time and drawing

		/// <summary>Time goes on. True: the picture is a new one.</summary>
		public bool Tick(float dt)
		{
			if (dt > .25f) dt = .25f; time += dt; since += dt; if ((Now == Show.Desk || Now == Show.Resting) && Near.Tick(dt)) dirty = true;
			switch (Now)
			{
				case Show.Starting: if (since > 2.1f) { Now = Show.Desk; idle = 0f; Host.Sound(PcSound.Start); } dirty = true; break;
				case Show.Resting: stars.Move(dt); for (int i = 0; i < Windows.Count; i++) if (Windows[i].Restless) Windows[i].Tick(dt); dirty = true; break;
				case Show.Ended: if (since > 6f) { since = -999f; Host.SwitchedOff(); } break;
				default:
					if (busy > 0f) { busy -= dt; if (busy <= 0f) { Action a = soon; soon = null; dirty = true; if (a != null) a(); } }
					int rest = PcSet.Delays[Data.Set.Delay]; idle += dt; for (int i = 0; i < Windows.Count; i++) if (Windows[i].StaysUp) idle = 0f; if (rest > 0 && idle > rest && held == null && drag == null) { Rest(); break; }
					if (gull != null) { gull.Tick(dt); if (gull.Gone) gull = null; moved = true; } if (Taken != takenThen) { takenThen = Taken; deskOld = true; }
					foreach (PcWindow w in Windows.ToList()) if (!w.Closed) Only(w, () => { if (w.Tick(dt)) dirty = true; }); string c = Host.Clock; if (c != clock) { clock = c; moved = true; } if (Letters != letters) { letters = Letters; moved = true; } break;
			}
			// (seventy times a second at most)
			painted += dt; if (!dirty && !moved && !deskOld && !Windows.Any(w => w.Old && !w.Small && !w.Under)) return false; if (painted < .013f && !dirty) return false; painted = 0f; Compose(Budget); return true;
		}

		/// <summary>Milliseconds a frame for drawing what isn't in front.</summary>
		internal static float Budget = .8f; readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch(); PcScreen ground;
		/// <summary>All of it, now.</summary>
		public void Paint() { dirty = true; Compose(1e9f); }
		/// <summary>
		/// Every window and the desktop has a picture of its own, made anew when it is out of date: the one in front (and one never drawn) at once, the others as long as the budget lasts,
		/// the rest in the frames after this. Put together from back to front; when only the one in front has changed, it alone.
		/// </summary>
		void Compose(float budget)
		{
			PcScreen g = Screen; PcLook.Use(Data.Set.Theme); bool all = dirty; dirty = false;
			if (Now != Show.Desk) { moved = deskOld = true; foreach (PcWindow w in Windows) w.Old = true; }
			if (Now == Show.Starting) { Starts(g, since); return; }
			if (Now == Show.Resting) { stars.Draw(g); return; }
			if (Now == Show.Ended) { g.Fill(0, 0, W, H, 0); g.Middle(0, 190, W, "It is now safe to leave the computer", 0xF0A030, false, 2); g.Middle(0, 220, W, "and go back to the raft.", 0xF0A030, false, 2); g.Middle(0, 262, W, "(The sea was never switched off.)", 0x8A5C1C); return; }
			foreach (PcWindow w in Windows) if (!born.Contains(w)) born.Add(w); if (born.Count > 40) born.RemoveAll(w => w.Closed);
			watch.Reset(); watch.Start(); PcWindow front = Front; bool whole = all || moved; if (all) deskOld = true; moved = false;
			for (int i = Windows.Count - 1; i >= 0; i--)
			{
				PcWindow w = Windows[i]; bool lit = w == front; if (all || lit != w.LitThen) w.Old = true; if (w.Small) continue; bool same = w.Kept != null && w.Kept.W == w.OuterW && w.Kept.H == w.OuterH; if (!same || w.ShownX != w.X || w.ShownY != w.Y || lit != w.LitThen) whole = true;
				w.Under = false; for (int k = i + 1; k < Windows.Count && !w.Under; k++) { PcWindow o = Windows[k]; w.Under = !o.Small && o.X <= w.X && o.Y <= w.Y && o.X + o.OuterW >= w.X + w.OuterW && o.Y + o.OuterH >= w.Y + w.OuterH; }
				if (w.Under || same && (!w.Old || !lit && watch.Elapsed.TotalMilliseconds > budget)) continue; if (!same) w.Kept = new PcScreen(w.OuterW, w.OuterH); w.Old = false; w.LitThen = lit; if (!lit) whole = true; w.Kept.Shift(-w.X, -w.Y); Window(w.Kept, w, lit); w.Kept.Shift(w.X, w.Y);
			}
			if (ground == null || deskOld && watch.Elapsed.TotalMilliseconds <= budget + .2f) { if (ground == null) ground = new PcScreen(W, H); deskOld = false; whole = true; Desk(ground); }
			if (gull != null || carry != null || menu != null) whole = true;
			if (whole) { g.Copy(ground, 0, 0); foreach (PcWindow w in Windows) if (!w.Small && !w.Under) { g.Copy(w.Kept, w.X, w.Y); w.ShownX = w.X; w.ShownY = w.Y; } } else if (front != null) g.Copy(front.Kept, front.X, front.Y);
			if (gull != null) gull.Draw(g); Bar(g); if (carry != null) { int cx = MouseX - carryX + (PcShelf.CellW - 32) / 2, cy = MouseY - carryY + 2; g.Draw(PcArt.Icon(carry.Icon), cx, cy); g.Dither(cx, cy, 32, 32, PcLook.Desk); } if (menu != null) Dropped(g);
		}

		static void Starts(PcScreen g, float t)
		{
			for (int y = 0; y < 330; y++) { int k = y * 100 / 330; g.Fill(0, y, W, 1, (20 + k / 3) << 16 | (60 + k) << 8 | Math.Min(255, 120 + k)); } g.Fill(0, 330, W, 150, 0x0E3A68);
			g.Oval(430, 60, 80, 80, 0xFFE9A0); PcScreen logo = PcArt.Icon("logo"); g.Draw(logo, 192, 72 + (int)Math.Round(Math.Sin(t * 2.6f) * 4), 8);
			for (int x = 0; x < W; x++) { int a = (int)Math.Round(Math.Sin(x * .035f + t * 2f) * 6); g.Fill(x, 318 + a, 1, 8, 0x34A0E8); g.Fill(x, 326 + a, 1, 20, 0x1C5CB0); }
			g.Middle(2, 362, W, Name, 0x06203C, true, 5); g.Middle(0, 360, W, Name, 0xFFFFFF, true, 5); g.Middle(0, 424, W, "Pumping out the bilge...", 0x9CD8F8);
			g.Frame(219, 444, 202, 14, 0x9CD8F8); int n = Math.Min(20, (int)(t / 2f * 20f)); for (int i = 0; i < n; i++) g.Fill(222 + i * 10, 447, 8, 8, 0xF08A24);
		}

		/// <summary>The empty desktop with its icons.</summary>
		void Desk(PcScreen g)
		{
			PcFile p = Data.Set.Own > 0 ? Data.File(Data.Set.Own) : null; if (p != null && p.Picture) { g.Fill(0, 0, W, DeskH, PcLook.Desk); int x = (W - PcData.PictureW) / 2, y = (DeskH - PcData.PictureH) / 2 + 20; g.Sunken(x, y, PcData.PictureW, PcData.PictureH); g.Draw(p.Dots, PcData.PictureW, PcData.PictureH, x, y, PcLook.Sixteen); } else PcPapers.Draw(g, Data.Set.Paper);
			PcScreen.Place at = g.Go(0, 0, W, DeskH); desk.Draw(g, onDesk); g.Back(at);
		}

		void Window(PcScreen g, PcWindow w, bool front)
		{
			g.Raised(w.X, w.Y, w.OuterW, w.OuterH); int x = w.X + PcWindow.Edge, y = w.Y + PcWindow.Edge, wide = w.W;
			for (int i = 0; i < wide; i++) g.Fill(x + i, y, 1, PcWindow.Bar - 1, front ? Mix(PcLook.Title, PcLook.TitleTo, i / (float)wide) : PcLook.TitleOff);
			g.Draw(PcArt.Icon(w.Icon, true), x + 1, y); g.Text(x + 20, y + 5, PcFont.Fit(w.Title, wide - 60, true), front ? 0xFFFFFF : 0xD0D0CC, true);
			for (int n = 0; n < (w.CanShrink ? 2 : 1); n++)
			{
				int bx = ButtonX(w, n), by = y + 2; bool down = held == w && pushed == n && ButtonAt(w, MouseX, MouseY) == n; if (down) g.Pushed(bx, by, 15, 13); else g.Raised(bx, by, 15, 13); int o = down ? 1 : 0;
				if (n == 0) for (int k = 0; k < 7; k++) { g.Fill(bx + 4 + k + o - (k == 6 ? 0 : 0), by + 3 + k + o, 1, 1, 0); g.Fill(bx + 4 + k + o + 1, by + 3 + k + o, 1, 1, 0); g.Fill(bx + 10 - k + o, by + 3 + k + o, 2, 1, 0); } else g.Fill(bx + 4 + o, by + 8 + o, 6, 2, 0);
			}
			if (w.Menus.Count > 0) { int mx = x + 1, my = y + PcWindow.Bar; for (int i = 0; i < w.Menus.Count; i++) { int n = NameW(w.Menus[i]); bool on = menuOf == w && menuNo == i; if (on) g.Fill(mx, my, n, 15, PcLook.Chosen); g.Text(mx + 6, my + 4, w.Menus[i].Name, on ? 0xFFFFFF : 0); mx += n; } }
			PcScreen.Place p = g.Go(x, y + PcWindow.Bar + w.MenuH, w.W, w.H); w.Draw(g); g.Back(p);
		}
		static int Mix(int a, int b, float t) { int r = 0; for (int s = 0; s < 24; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * t) << s; } return r; }

		void Bar(PcScreen g)
		{
			g.Fill(0, DeskH, W, TaskH, PcLook.Face); g.Fill(0, DeskH + 1, W, 1, 0xFFFFFF); if (start) g.Pushed(2, DeskH + 4, 60, 20); else g.Raised(2, DeskH + 4, 60, 20); int o = start ? 1 : 0; g.Draw(PcArt.Icon("logo", true), 6 + o, DeskH + 6 + o); g.Text(26 + o, DeskH + 11 + o, "Start", 0, true);
			List<PcWindow> t = Tasks; int tw = TaskW(t.Count); PcWindow f = Front; while (f != null && f.Over != null) f = f.Over;
			for (int i = 0; i < t.Count; i++) { int x = 68 + i * tw; bool on = t[i] == f && !t[i].Small; if (on) { g.Pushed(x, DeskH + 4, tw - 3, 20); g.Dither(x + 2, DeskH + 6, tw - 7, 16, 0xFFFFFF); } else g.Raised(x, DeskH + 4, tw - 3, 20); g.Draw(PcArt.Icon(t[i].Icon, true), x + 4, DeskH + 6 + (on ? 1 : 0)); g.Text(x + 23, DeskH + 11 + (on ? 1 : 0), PcFont.Fit(t[i].Title, tw - 32, on), 0, on); }
			if (Letters == 2) PcPost.Envelope(g, W - 72, DeskH + 9, false, false);
			g.Fill(W - 51, DeskH + 5, 47, 18, PcLook.Face); g.Hollow(W - 51, DeskH + 5, 47, 18); g.Middle(W - 51, DeskH + 11, 48, clock.Length > 0 ? clock : Host.Clock);
		}

		void Dropped(PcScreen g)
		{
			int h = MenuTall(); g.Raised(menuX, menuY, menuW, h); int y = menuY + 3, x = menuX + Strip + 3;
			if (start) { g.Fill(menuX + 3, menuY + 3, 20, h - 6, PcLook.TitleOff); var s = new PcScreen(PcFont.Wide(Name, true) * 2, 18); s.Text(0, 1, Name, 0xFFFFFF, true, 2); PcScreen t = s.Turned(); g.Draw(t, menuX + 4, menuY + h - 8 - t.H); }
			for (int i = 0; i < menu.Count; i++)
			{
				PcItem m = menu[i]; int r = RowH(m); if (m.Line) { g.Groove(x + 1, y + 2, menuX + menuW - x - 5); y += r; continue; } bool on = i == menuAt && !m.Off; if (on) g.Fill(x, y, menuX + menuW - 3 - x, r, PcLook.Chosen); int c = m.Off ? PcLook.Shade : on ? 0xFFFFFF : 0, ty = y + (r - 7) / 2;
				if (m.Icon != null) g.Draw(PcArt.Icon(m.Icon, true), x + 4, y + (r - 16) / 2); if (m.Ticked) { g.Line(x + 5, ty + 3, x + 7, ty + 5, c, 2); g.Line(x + 7, ty + 5, x + 11, ty + 1, c, 2); } if (m.Off) g.Text(x + (start ? 28 : 19), ty + 1, m.Text, 0xFFFFFF); g.Text(x + (start ? 27 : 18), ty, m.Text, c); if (m.Key != null) g.Right(menuX + menuW - 8, ty, m.Key, c); y += r;
			}
		}

		/// <summary>A push button with a word on it.</summary>
		public static void Button(PcScreen g, int x, int y, int w, int h, string text, bool down, bool first = false)
		{
			if (first) { g.Frame(x - 1, y - 1, w + 2, h + 2, 0); } if (down) g.Pushed(x, y, w, h); else g.Raised(x, y, w, h); int o = down ? 1 : 0; g.Middle(x + o, y + (h - 7) / 2 + o, w, text);
		}

		/// <summary>What stands on its screen in the world: the desktop, with nobody's window open.</summary>
		public static PcScreen Still(PcData data) { var o = new PcOs(new Nobody(), data ?? new PcData(), 1); o.Now = Show.Desk; o.Paint(); return o.Screen; }
		/// <summary>The hand as it is now: "busy", "text", "cross" or "arrow"; null: none (the stars, the start).</summary>
		public string Hand { get { if (Now != Show.Desk) return null; if (Busy) return "busy"; if (menu != null || drag != null || carry != null) return "arrow"; PcWindow w = held ?? Under(MouseX, MouseY); string h = (w != null && Topmost(w) == w ? w.Hand(OwnX(w, MouseX), OwnY(w, MouseY)) : null) ?? "arrow"; return h == "none" ? null : h; } }
		sealed class Nobody : IPcHost { public string Clock { get { return "12:00"; } } public string Player { get { return ""; } } public List<string[]> Facts() { return new List<string[]>(); } public void Sound(PcSound s) { } public void Changed(string part) { } public void Scored(string board, int value) { } public void Copied(string text) { } public string Kept(string key) { return ""; } public void Keep(string key, string text) { } public void Tell(string program, string text) { } public string Pasted() { return ""; } public void SwitchedOff() { } }

		#endregion
	}
}
