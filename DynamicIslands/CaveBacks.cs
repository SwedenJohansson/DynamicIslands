using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// Raft draws its cave pieces' rock shells (Balboa's dens, the tunnels) from inside only: from outside - in the editor, or
	/// over a gap in the ground - and from inside wherever one fold of a shell is seen from behind, you looked through them (X7).
	/// Every cave piece gets its shell a second time, each face turned the other way: the same rock, seen from outside. Raft's
	/// meshes can't be read by the mod, so each is read back from the graphics card once (Unity 2021's mesh buffers).
	/// </summary>
	public static class CaveBacks
	{
		/// <summary>Name of the back's object (under each of the piece's meshes).</summary>
		public const string Name = "CaveBack";

		static readonly Dictionary<Mesh, Mesh> made = new Dictionary<Mesh, Mesh>();
		static bool warned;

		/// <summary>Selene's rooms, tunnels and doors (Raft's own walls, ceilings, floors and door frames inside the station):
		/// drawn from inside only too, so a room's outer wall - or its ceiling seen from above - showed the room through it (X7).</summary>
		public const string SelenePrefix = "TP_Selene_Int_";

		/// <summary>A piece that gets its backs: a cave piece's shell, or one of Selene's inside pieces.</summary>
		public static bool Wants(string name)
		{
			if (string.IsNullOrEmpty(name)) return false;
			PropInfo p = RaftProps.Get(name);
			return (p != null && p.IsCave) || name.StartsWith(SelenePrefix, System.StringComparison.Ordinal);
		}

		/// <summary>Raft's furniture and fittings without a back, made to stand against a wall (12-29, measured by CIOpenSides: seen
		/// from one side and not from the opposite one): free on a floor you looked through them.</summary>
		static readonly HashSet<string> open = new HashSet<string>
		{
			"Apartment_Ext_BaseMidMidWall", "Apartment_Int_BasePillar02", "Elevator",
			"Flotation", "FlotationBase_Ladders", "Phone", "PlantationDoorFrame", "RT_PowerBox", "RT_WindMill", "Relay_Roof_End", "Shower_01",
			"TP_IcePillar01", "TP_IcePillar02", "TP_IcePillar04_Snow", "TP_LaserControlPanel_lever", "TP_MirrorHousing_Rotating",
			"TP_Moontown_Bridge", "TP_RotatingRedLight", "TP_SeleneEntranceKeyPanel_Base", "TP_SeleneReactorControls",
			"TangaroaStoreSign_SeasideBarber_Pole", "Tangaroa_BathroomSink", "Tangaroa_CockpitLaunchKeypad",
			"UT_ElectricCableHub01", "UT_Harpoon_Base", "VG_DecorationPrefabBase_Pipe_ThickToThin Variant", "VG_LoungeCouch", 
			"VP_GarageDoor", "VP_GarageDoor_KeyHole", "VP_MotherlodeElevatorTrack_CompleteSet"
		};

		/// <summary>The same with a plain, matt back: boards, signs and mirrors (or their text would stand there in mirror writing), counters and cupboards.</summary>
		static readonly HashSet<string> boards = new HashSet<string>
		{
			"RadiationMap_Off", "RadiationMap_On", "TangaroaNumberSign1", "TangaroaNumberSign2", "TangaroaNumberSign3", "TangaroaStoreSign_SeasideBarber", "TangaroaStoreSign_VRArcade",
			"Tangaroa_BathroomMirror", "Tangaroa_BoardRoomKit_WhiteBoard", "VG_DecorationPrefabBase_Mirror Variant", "VG_DecorationPrefabBase_ProjectorScreen Variant",
			"VG_SignAuthorized", "VG_SignBridge", "VG_SignCaptainsQuarters", "VP_Whiteboard",
			// (furniture made to stand against a wall: its raw back, or the shine of its front stands on a smooth shell like glass)
			"Tangaroa_Cockpit_Seats", "Claw_ControlBoard", "Counter Left", "Counter Mid", "Counter Right", "Cupboard", "TP_LaserControlPanel", "TP_LaserDoorPanel", "TangaroaKitchen_Bench4", "TangaroaKitchen_Bench4_Sink", "TangaroaKitchen_Bench5", "TangaroaKitchen_Bench5_Sink", "TangaroaKitchen_BenchCabinet1", "TangaroaKitchen_BenchCabinet2", "TangaroaKitchen_BenchCabinet2_Openable", "TangaroaKitchen_BenchDrawers", "TangaroaKitchen_BenchCabinet1_Openable", "TangaroaKitchen_BenchDrawers_Openable", "TangaroaKitchen_Island_WineShelf", "TangaroaKitchen_StoveOven", "TangaroaKitchen_TopCabinet1", "VG_ControlBoard", "VG_LoungeBar1", "VG_LoungeBar2", "VG_LoungeBarShelf", "VG_LoungeStage"
		};
		static readonly Color BoardBack = new Color(0.36f, 0.33f, 0.29f);

		/// <summary>A piece of furniture, a fitting or a sign that gets the back Raft left out.</summary>
		public static bool IsOpen(string name) { return !string.IsNullOrEmpty(name) && (open.Contains(name) || boards.Contains(name)); }

		/// <summary>Something you look through anyway (glass, a glow), or a surface its material draws from both sides already.</summary>
		static bool NoBack(MeshRenderer r)
		{
			foreach (Material m in r.sharedMaterials)
				if (m != null && m.renderQueue < 2900 && !(m.HasProperty("_Cull") && m.GetFloat("_Cull") == 0f)) return false;
			return true;
		}

		/// <summary>The backs come and go with the fronts they belong to at a distance (a piece with levels of detail).</summary>
		static void WithLods(GameObject piece)
		{
			foreach (LODGroup g in piece.GetComponentsInChildren<LODGroup>(true))
			{
				LOD[] lods = g.GetLODs();
				for (int i = 0; i < lods.Length; i++)
				{
					var all = new List<Renderer>(lods[i].renderers);
					foreach (Renderer r in lods[i].renderers)
					{
						Transform b = r != null ? r.transform.Find(Name) : null;
						Renderer br = b != null ? b.GetComponent<Renderer>() : null;
						if (br != null && !all.Contains(br)) all.Add(br);
					}
					lods[i].renderers = all.ToArray();
				}
				g.SetLODs(lods);
			}
		}

		/// <summary>The collider belongs to a piece drawn from both sides (its backs added): a look meeting its back sees it.</summary>
		public static bool DrawnBothSides(Collider c)
		{
			for (Transform t = c != null ? c.transform : null; t != null; t = t.parent)
			{
				string n = t.name.Replace("(Clone)", "").Trim();
				if (Wants(n)) return Has(t);
				if (IsOpen(n)) return true;
			}
			return false;
		}

		/// <summary>A cave piece or a Selene piece just placed or spawned (editor or world): its faces get their other side.</summary>
		public static void Add(GameObject piece, string name)
		{
			TubeLids.Add(piece, name); // (an open tube's ends: Raft's concrete footing, its ice pillars)
			bool furniture = IsOpen(name);
			if (piece == null || !furniture && !Wants(name)) return;
			foreach (MeshFilter mf in piece.GetComponentsInChildren<MeshFilter>(true))
			{
				if (mf.name == Name || mf.name == BodyName || mf.name == TubeLids.Name || mf.name == CaveTool.MouthName || mf.name == CaveTool.JoinName || mf.sharedMesh == null || mf.transform.Find(Name) != null) continue;
				MeshRenderer r = mf.GetComponent<MeshRenderer>();
				if (r == null || furniture && NoBack(r)) continue;
				Mesh back = Back(mf.sharedMesh);
				// (a bigger mesh of Raft's reads back as zeros: the piece's own mesh once more, drawn from inside by its material)
				bool inside = furniture && unread.Contains(mf.sharedMesh);
				if (inside) back = mf.sharedMesh;
				if (back == null) continue;
				var go = new GameObject(Name);
				go.layer = mf.gameObject.layer;
				go.transform.SetParent(mf.transform, false);
				go.AddComponent<MeshFilter>().sharedMesh = back;
				MeshRenderer br = go.AddComponent<MeshRenderer>();
				br.sharedMaterials = boards.Contains(name) ? r.sharedMaterials.Select(m => PaintSkin.Of(BoardBack, false)).ToArray() : r.sharedMaterials;
				if (inside) br.sharedMaterials = r.sharedMaterials.Select(m => Inside(m, boards.Contains(name))).ToArray();
				br.shadowCastingMode = r.shadowCastingMode; // (so the roof shades the cave from the sun too: the inside's roof faces away from it)
				br.receiveShadows = r.receiveShadows;
				br.enabled = r.enabled;
			}
			if (name == "TangaroaKitchen_StoveOven") Body(piece, new Vector3(-0.375f, 0.4975f, -0.365f), new Vector3(0.74f, 0.975f, 0.65f), new Color(0.13f, 0.14f, 0.16f));
			// (Raft's windmill has its foot's open back against a wall: a plate over it, set into the rim. The piece itself has scale 2)
			if (name == "RT_WindMill") Body(piece, new Vector3(-0.0125f, 0.0115f, 0.04f), new Vector3(1.05f, 0.51f, 0.03f), new Color(0.60f, 0.62f, 0.62f));
			if (furniture) WithLods(piece);
		}

		public const string BodyName = "CI body";

		/// <summary>Raft's kitchen stove has a front and a top but no sides (there it stands between two cabinets): a plain dark body
		/// inside, so its top doesn't hang in the air from beside.</summary>
		static void Body(GameObject piece, Vector3 at, Vector3 size, Color colour)
		{
			if (piece.transform.Find(BodyName) != null) return;
			var go = new GameObject(BodyName);
			go.layer = piece.layer;
			go.transform.SetParent(piece.transform, false);
			go.transform.localPosition = at;
			go.transform.localScale = size;
			go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
			go.AddComponent<MeshRenderer>().sharedMaterial = PaintSkin.Of(colour, false);
		}

		/// <summary>Meshes whose points came back from the graphics card as zeros.</summary>
		static readonly HashSet<Mesh> unread = new HashSet<Mesh>();
		static readonly Dictionary<string, Material> insides = new Dictionary<string, Material>();

		/// <summary>A material that draws a mesh's faces from behind only: Unity's particle surface has a cull switch, and lights
		/// like Raft's own Standard. With the piece's picture, or plain and matt.</summary>
		static Material Inside(Material of, bool plain)
		{
			if (of == null) return null;
			plain = plain || !of.HasProperty("_MainTex") || of.mainTexture == null;
			string key = plain ? "plain" : of.GetInstanceID().ToString();
			Material m;
			if (insides.TryGetValue(key, out m) && m != null) return m;
			Shader s = Shader.Find("Particles/Standard Surface");
			if (s == null) s = Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(x => x.name == "Particles/Standard Surface");
			if (s == null) return of;
			m = new Material(s) { name = "CI inside " + key, hideFlags = HideFlags.DontUnloadUnusedAsset, enableInstancing = true };
			m.color = plain ? BoardBack : of.HasProperty("_Color") ? of.color : Color.white;
			if (!plain && of.HasProperty("_MainTex")) { m.mainTexture = of.mainTexture; m.mainTextureScale = of.mainTextureScale; m.mainTextureOffset = of.mainTextureOffset; }
			m.SetFloat("_Mode", 0f); m.SetFloat("_Cull", 1f); m.SetFloat("_ZWrite", 1f);
			m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.Zero);
			m.SetFloat("_Glossiness", 0.08f); m.SetFloat("_Metallic", 0f);
			m.SetOverrideTag("RenderType", "Opaque"); m.renderQueue = 2000;
			insides[key] = m;
			return m;
		}

		/// <summary>Tests (CIBackLook): 0 normals and tangents' handedness flipped (the backs as made), 1 faces turned only, 2 normals only.</summary>
		internal static int TestFlip;

		/// <summary>Tests: every back made again from its piece's mesh (after TestFlip changed); returns how many.</summary>
		internal static int Remake()
		{
			made.Clear();
			int n = 0;
			foreach (MeshFilter mf in Object.FindObjectsOfType<MeshFilter>())
			{
				MeshFilter front = mf.name == Name && mf.transform.parent != null ? mf.transform.parent.GetComponent<MeshFilter>() : null;
				if (front == null || front.sharedMesh == null) continue;
				Mesh b = Back(front.sharedMesh);
				if (b != null) { mf.sharedMesh = b; n++; }
			}
			return n;
		}

		/// <summary>The cave piece's meshes have their backs (tests). Not the mod's own rock on it - a mouth, a join, a den's wall
		/// (made later, drawn from both sides itself): without a back of its own, a walled den counted as drawn one-sided, so
		/// CICaveInside called its shell's backs see-through (Ada's Round, 11-06).</summary>
		public static bool Has(Transform piece)
		{
			foreach (MeshFilter mf in piece.GetComponentsInChildren<MeshFilter>(true))
				if (mf.name != Name && mf.name != CaveTool.MouthName && mf.name != CaveTool.JoinName && mf.name != CaveTool.PlugName && mf.sharedMesh != null && mf.GetComponent<MeshRenderer>() != null && mf.transform.Find(Name) == null) return false;
			return true;
		}

		/// <summary>The mesh turned inside out: same points, faces wound the other way, normals reversed. Null: couldn't be read.</summary>
		static Mesh Back(Mesh m)
		{
			Mesh back;
			if (made.TryGetValue(m, out back)) return back;
			back = null;
			try
			{
				VertexAttributeDescriptor[] attrs = m.GetVertexAttributes();
				int count = m.vertexCount;
				var streams = new byte[m.vertexBufferCount][];
				for (int s = 0; s < streams.Length; s++)
					using (GraphicsBuffer vb = m.GetVertexBuffer(s))
					{
						streams[s] = new byte[vb.count * vb.stride];
						vb.GetData(streams[s]);
					}
				if (streams.All(x => x.All(v => v == 0))) unread.Add(m);
				// (the normals reversed; and the tangents' handedness, so a bumpy surface stays bumped the same way)
				if (TestFlip != 1) Flip(m, streams, VertexAttribute.Normal, 3);
				if (TestFlip == 0) Flip(m, streams, VertexAttribute.Tangent, 1);
				byte[] index;
				using (GraphicsBuffer ib = m.GetIndexBuffer())
				{
					index = new byte[ib.count * ib.stride];
					ib.GetData(index);
				}
				int size = m.indexFormat == IndexFormat.UInt16 ? 2 : 4;
				for (int sm = 0; sm < m.subMeshCount; sm++)
				{
					SubMeshDescriptor d = m.GetSubMesh(sm);
					if (d.topology != MeshTopology.Triangles) continue;
					for (int i = d.indexStart; i + 2 < d.indexStart + d.indexCount; i += 3)
						for (int b = 0; b < size; b++)
						{
							byte t = index[(i + 1) * size + b];
							index[(i + 1) * size + b] = index[(i + 2) * size + b];
							index[(i + 2) * size + b] = t;
						}
				}
				back = new Mesh { name = m.name + " (back)" };
				back.SetVertexBufferParams(count, attrs);
				for (int s = 0; s < streams.Length; s++) back.SetVertexBufferData(streams[s], 0, 0, streams[s].Length, s, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
				back.SetIndexBufferParams(index.Length / size, m.indexFormat);
				back.SetIndexBufferData(index, 0, 0, index.Length, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
				back.subMeshCount = m.subMeshCount;
				for (int sm = 0; sm < m.subMeshCount; sm++) back.SetSubMesh(sm, m.GetSubMesh(sm), MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
				back.bounds = m.bounds;
				back.UploadMeshData(true);
			}
			catch (System.Exception e)
			{
				back = null;
				if (!warned) Debug.LogWarning("[CUSTOM ISLANDS] A cave piece's outside couldn't be made (" + m.name + "): " + e.Message);
				warned = true;
			}
			made[m] = back;
			return back;
		}

		/// <summary>Negates the first n components of an attribute in the raw vertex data, whatever number format it is in.</summary>
		static void Flip(Mesh m, byte[][] streams, VertexAttribute a, int n)
		{
			if (!m.HasVertexAttribute(a)) return;
			int s = m.GetVertexAttributeStream(a), offset = m.GetVertexAttributeOffset(a), stride = m.GetVertexBufferStride(s), dim = m.GetVertexAttributeDimension(a);
			VertexAttributeFormat f = m.GetVertexAttributeFormat(a);
			byte[] data = streams[s];
			int first = a == VertexAttribute.Tangent ? 3 : 0, last = a == VertexAttribute.Tangent ? Mathf.Min(dim, 4) : Mathf.Min(dim, n); // (a tangent: just its w)
			if (a == VertexAttribute.Tangent && dim < 4) return;
			for (int v = 0; v * stride + offset < data.Length; v++)
				for (int c = first; c < last; c++)
				{
					switch (f)
					{
						case VertexAttributeFormat.Float32:
						{
							int at = v * stride + offset + c * 4;
							data[at + 3] ^= 0x80; // (the sign bit: little-endian, the last byte)
							break;
						}
						case VertexAttributeFormat.Float16:
						{
							int at = v * stride + offset + c * 2;
							data[at + 1] ^= 0x80;
							break;
						}
						case VertexAttributeFormat.SNorm8:
						{
							int at = v * stride + offset + c;
							data[at] = (byte)(sbyte)Mathf.Max(-127, -(sbyte)data[at]);
							break;
						}
						case VertexAttributeFormat.SNorm16:
						{
							int at = v * stride + offset + c * 2;
							short x = (short)(data[at] | (data[at + 1] << 8));
							x = (short)Mathf.Max(-32767, -x);
							data[at] = (byte)(x & 0xff);
							data[at + 1] = (byte)((x >> 8) & 0xff);
							break;
						}
					}
				}
		}
	}
}
