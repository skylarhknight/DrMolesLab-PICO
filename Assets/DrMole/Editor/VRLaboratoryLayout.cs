using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrMole.Editor
{
    // The approved 6.4m room, authored in entry-relative coordinates. +Z is forward.
    // This class only places validated component prefabs. The scene builder owns
    // materials, glazing, static batches, lighting, probes, baking and persistence.
    public static class VRLaboratoryLayout
    {
        public const int LogicalInstanceCount = 203;
        public const int ComponentPlacementCount = 227;

        [Serializable] public sealed class Placement
        {
            public string id, sourceId, zone;
            public GameObject instance;
            public bool dynamic;
            public string familyInstance, note;
            public string stationProp;
            public bool countsAsFamily;
            public Vector3 authoredScale, sourceBoundsMin, sourceBoundsMax, roomPosition;
            public Vector3 leftHandTip, rightHandTip;
            public Quaternion roomRotation;
        }

        // JsonUtility fills these fields directly from the audited export manifests.
#pragma warning disable 0649
        [Serializable] sealed class ExportManifest { public Model[] models; }
        [Serializable] sealed class Model { public string id; public float[] boundsMin, boundsMax; }
        [Serializable] sealed class CritterManifest { public Critter[] critters; }
        [Serializable] sealed class Critter
        {
            public string imageId;
            public BoundsRecord bounds;
            public Hands workingHandAnchors;
        }
        [Serializable] sealed class BoundsRecord { public float[] min, max; }
        [Serializable] sealed class Hands { public Hand L, R; }
        [Serializable] sealed class Hand { public float[] tip; }
#pragma warning restore 0649

        static readonly Dictionary<string, int> Expected = new Dictionary<string, int>
        {
            {"A01",20},{"A02",8},{"A03",12},{"A04",24},{"A05",16},{"A06",4},
            {"A07",2},{"A08",2},{"A09",1},{"A10",6},
            {"C01",1},{"C02",1},{"C03",1},{"E01",1},{"E02",1},
            {"F01",7},{"F02",2},{"F03",4},{"F04",2},{"F05",3},{"F06",3},
            {"F07",2},{"F08",2},{"F09",1},{"F10",1},{"F11",1},
            {"L01",2},{"L02",3},{"M01",1},{"M02",1},{"M03",1},{"M04",1},{"M05",1},
            {"P01",20},{"P02",8},{"P03",5},{"P04",4},{"P05",3},{"P06",7},
            {"P07",3},{"P08",2},{"P09",1},{"P10",2},{"P11",1},{"P12",1},
            {"P13",1},{"P14",3},{"P15",3},{"P16",1}
        };

        sealed class Author
        {
            readonly Transform room;
            readonly Dictionary<string, Transform> zones = new Dictionary<string, Transform>();
            readonly Dictionary<string, Model> models;
            readonly Dictionary<string, Critter> critters;
            readonly Dictionary<string, int> serials = new Dictionary<string, int>();
            readonly Dictionary<string, int> families = new Dictionary<string, int>();
            public readonly List<Placement> placements = new List<Placement>();

            public Author(Transform root)
            {
                room = root;
                var exported = JsonUtility.FromJson<ExportManifest>(File.ReadAllText("ArtSource/VRLaboratory/UnityExport/manifest.json"));
                models = exported.models.ToDictionary(m => m.id);
                var characters = JsonUtility.FromJson<CritterManifest>(File.ReadAllText("ArtSource/VRLaboratory/UnityExport/Critters/manifest.json"));
                critters = characters.critters.ToDictionary(c => c.imageId);
                foreach (var character in critters.Values)
                    models.Add(character.imageId, new Model { id = character.imageId,
                        boundsMin = character.bounds.min, boundsMax = character.bounds.max });
                foreach (string name in new[] { "ShellFloor", "ShellCeiling", "ShellNorth", "ShellSouth", "ShellWest", "ShellEast",
                    "FrontBank", "LeftStation", "RightStation", "RearStation", "WashBay", "RearStorage", "Researchers", "BenchSurround", "FloatingWorktop" })
                {
                    if (room.Find(name) != null) throw new InvalidOperationException("Populate requires an empty laboratory root; found " + name);
                    zones.Add(name, Group(room, name, Vector3.zero, Quaternion.identity));
                }
            }

            public Transform Zone(string name) => zones[name];

            public Transform Frame(string zone, string name, Vector3 position, float yaw = 0)
                => Group(Zone(zone), name, position, Quaternion.Euler(0, yaw, 0));

            public string Family(string source)
            {
                families.TryGetValue(source, out int serial); families[source] = ++serial;
                return source + "_" + serial.ToString("D2");
            }

            public Placement Put(string id, string zone, Transform parent, Vector3 position, float yaw = 0,
                float uniformScale = 1, string source = null, string family = null, bool primary = true, string note = null)
                => Put(id, zone, parent, position, Quaternion.Euler(0, yaw, 0), Vector3.one * uniformScale,
                    source, family, primary, note);

            public Placement Put(string id, string zone, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale,
                string source = null, string family = null, bool primary = true, string note = null)
            {
                source = source ?? id.Split('-')[0];
                family = family ?? Family(source);
                if (!models.TryGetValue(id, out var model)) throw new InvalidDataException("Missing audited model bounds: " + id);
                var prefab = VRLaboratoryAssetBuilder.LoadPrefab(id);
                if (prefab == null) throw new InvalidDataException("Build the approved laboratory component prefab first: " + id);
                var instance = Object.Instantiate(prefab, parent, false);
                serials.TryGetValue(id, out int serial); serials[id] = ++serial;
                instance.name = id + "_" + serial.ToString("D2");
                instance.transform.localPosition = position;
                instance.transform.localRotation = rotation;
                instance.transform.localScale = scale;
                var placement = new Placement { id = id, sourceId = source, zone = zone, instance = instance,
                    dynamic = id == "C01" || id == "C02" || id == "C03" || id == "F07" || id == "F08",
                    familyInstance = family, countsAsFamily = primary, authoredScale = scale, note = note ?? "",
                    sourceBoundsMin = Point(model.boundsMin), sourceBoundsMax = Point(model.boundsMax),
                    roomPosition = room.InverseTransformPoint(instance.transform.position),
                    roomRotation = Quaternion.Inverse(room.rotation) * instance.transform.rotation };
                placements.Add(placement);
                if (critters.TryGetValue(id, out var character))
                {
                    placement.leftHandTip = Point(character.workingHandAnchors.L.tip);
                    placement.rightHandTip = Point(character.workingHandAnchors.R.tip);
                }
                return placement;
            }

            public Placement Fit(string id, string zone, Transform parent, Vector3 position, Vector3 dimensions, float yaw = 0, string note = null)
            {
                var model = models[id]; var size = Point(model.boundsMax) - Point(model.boundsMin);
                if (size.x <= 0 || size.y <= 0 || size.z <= 0) throw new InvalidDataException(id + ": cannot fit a zero-thickness component.");
                var scale = new Vector3(dimensions.x / size.x, dimensions.y / size.y, dimensions.z / size.z);
                return Put(id, zone, parent, position, Quaternion.Euler(0, yaw, 0), scale, note:
                    (note ?? "Metric module fit.") + " Authored XYZ scale " + scale.ToString("F5") + ".");
            }

            public void MovingProp(Placement placement, string role)
            {
                placement.dynamic = true;
                placement.stationProp = role;
            }

            public Transform Station(string zone, string name, Vector3 position, float yaw, float top, string characterId)
            {
                var frame = Frame(zone, name, position, yaw);
                Fit("F05", zone, frame, Vector3.zero, new Vector3(1.05f, top, .55f), note: "Approved station worktop height.");
                var hands = critters[characterId].workingHandAnchors;
                if (hands?.L?.tip == null || hands.R?.tip == null) throw new InvalidDataException(characterId + ": WorkingRest hand anchors are required.");
                float tipHeight = Mathf.Min(hands.L.tip[1], hands.R.tip[1]);
                float tipForward = (hands.L.tip[2] + hands.R.tip[2]) * .5f;
                // The bone tip lies inside the paw. These perch offsets account for the skin
                // beneath it; the per-clip audits measure actual clearance throughout the performances.
                float skinAllowance = characterId == "C01" ? .013f : characterId == "C02" ? .048f : .020f;
                float rise = top + .008f - tipHeight + skinAllowance;
                float behind = -.17f - tipForward;
                if (rise < .1f || rise > .32f) throw new InvalidDataException(characterId + ": unexpected working-pose perch height " + rise);
                // Contact soles sit forward of each import pivot. Size the step to cover the full
                // 15mm-high foot envelope while leaving clearance behind the cabinet.
                float soleCenter = characterId == "C01" ? .159f : characterId == "C02" ? .084f : .047f;
                float seatDepth = characterId == "C03" ? .15f : .20f;
                Fit("F06", zone, frame, new Vector3(0, 0, behind + soleCenter), new Vector3(.35f, rise, seatDepth),
                    note: "Low step perch centered under the actual soles; raised for the animated paw envelope, character scale one.");
                var researcherFrame = Frame("Researchers", name + "_Researcher", position, yaw);
                Put(characterId, "Researchers", researcherFrame, new Vector3(0, rise, behind), note:
                    "Per-clip skin audits verify positive paw clearance above the table. WorkingRest tips sit at local Z=-0.17m. Character scale stays one.");
                Put("L02", zone, frame, new Vector3(-.43f, top, .17f), 155, .70f,
                    note: "Small task lamp at the outer worktop corner; light source is scene-builder owned.");
                return frame;
            }

            public void JarTray(string zone, string name, Vector3 position, float yaw)
            {
                var frame = Frame(zone, name, position, yaw);
                Put("P06-bin", zone, frame, Vector3.zero);
                float[] xs = { -.0825f, 0, .0825f }; float[] scales = { .58f, .64f, .55f };
                for (int i = 0; i < 3; i++)
                    Put("P01", zone, frame, new Vector3(xs[i], .006f, 0), i == 1 ? 12 : -6, scales[i],
                        note: "Small capped reagent variant seated on the bin's interior floor.");
            }

            public void Rack(string zone, Transform parent, Vector3 position, float yaw = 0)
            {
                string family = Family("P03");
                var frame = Group(parent, family + "_Assembly", position, Quaternion.Euler(0, yaw, 0));
                if (zone == "RightStation") frame.localScale = Vector3.one * .70f;
                Put("P03-rack", zone, frame, Vector3.zero, family: family);
                foreach (float x in new[] { -.0826667f, .0826667f })
                {
                    var tube = Put("P03-tube", zone, frame, new Vector3(x, .04f, .028f), family: family, primary: false,
                        note: "Two occupied slots per six-slot rack; source-family triangle allowance retained.");
                    if (zone == "RightStation" && x > 0) MovingProp(tube, "ShakingTube");
                }
            }

            public void Balance(string zone, Transform parent, Vector3 position, float yaw)
            {
                string family = Family("M01"); var frame = Group(parent, "AnalyticalBalance", position, Quaternion.Euler(0, yaw, 0));
                Put("M01-base", zone, frame, Vector3.zero, family: family);
                Put("M01-shield", zone, frame, new Vector3(0, .06f, -.012f), family: family, primary: false,
                    note: "Audited seating transform; scene builder adds panes independently.");
            }

            public void Specimen()
            {
                string family = Family("M02"); var frame = Frame("FrontBank", "SealedCrystalSpecimen", new Vector3(2.01f, .86f, 2.78f));
                Put("M02-jar", "FrontBank", frame, Vector3.zero, family: family);
                Put("M02-crystal", "FrontBank", frame, new Vector3(0, .02772277f, 0), family: family, primary: false,
                    note: "Audited jar/crystal fit. Scene builder owns the shell's glass treatment.");
            }

            public void Filtration(Transform parent, float top)
            {
                string family = Family("M03"); var frame = Group(parent, "SupportedFiltration", new Vector3(-.13f, top, .04f), Quaternion.identity);
                Put("M03-stand", "RearStation", frame, Vector3.zero, family: family);
                Put("M03-funnel", "RearStation", frame, new Vector3(.058f, .1847143f, -.025f), family: family, primary: false);
                Put("P02", "RearStation", frame, new Vector3(.058f, .032f, -.025f), uniformScale: .8f,
                    source: "M03", family: family, primary: false,
                    note: "Additional P02-derived receiver belongs to M03, separately from eight standalone P02 instances.");
            }

            public void Stirrer(Transform hood)
            {
                string family = Family("M04");
                // The measured hood deck is .865m, rather than the rounded .90m proposal.
                var frame = Group(hood, "HoodSideStirringSetup", new Vector3(.70f, .865f, .05f), Quaternion.identity);
                Put("M04-hotplate", "FrontBank", frame, Vector3.zero, family: family);
                Put("M04-probe", "FrontBank", frame, new Vector3(-.16903048f, 0, .00804466f), family: family, primary: false);
                Put("P14", "FrontBank", frame, new Vector3(0, .10f, -.01355911f), source: "M04", family: family, primary: false,
                    note: "Additional P14-derived beaker belongs to M04 and sits on the actual plate; probe enters its cavity.");
            }

            public void Pipettes(Transform parent, float top)
            {
                string family = Family("P13"); var frame = Group(parent, "MicropipetteSet", new Vector3(-.29f, top, -.093f), Quaternion.Euler(0, 180, 0));
                frame.localScale = Vector3.one * .65f;
                Put("P13-holder", "RightStation", frame, Vector3.zero, family: family);
                foreach (float x in new[] { -.07611111f, -.00311111f, .06988889f })
                {
                    var pipette = Put("P13-pipette", "RightStation", frame, new Vector3(x, .05990279f, -.01937129f), family: family, primary: false,
                        note: "Audited holder fit; three pipette copies counted within one P13 family instance.");
                    if (x < -.07f) MovingProp(pipette, "WorkingPipette");
                }
            }

            public void Validate()
            {
                var actual = placements.Where(p => p.countsAsFamily).GroupBy(p => p.sourceId).ToDictionary(g => g.Key, g => g.Count());
                foreach (var pair in Expected)
                    if (!actual.TryGetValue(pair.Key, out int count) || count != pair.Value)
                        throw new InvalidDataException(pair.Key + ": expected " + pair.Value + " logical instances, found " + count);
                if (actual.Count != Expected.Count || actual.Values.Sum() != LogicalInstanceCount || placements.Count != ComponentPlacementCount)
                    throw new InvalidDataException($"Laboratory layout coverage differs from 49 families / {LogicalInstanceCount} logical instances / {ComponentPlacementCount} split components.");
                foreach (var placement in placements)
                {
                    if (placement.id == "E02" || placement.id == "F07" || placement.id == "F08") continue;
                    var min = placement.sourceBoundsMin; var max = placement.sourceBoundsMax;
                    var matrix = room.worldToLocalMatrix * placement.instance.transform.localToWorldMatrix;
                    Bounds volume = new Bounds(matrix.MultiplyPoint3x4(min), Vector3.zero);
                    for (int i = 0; i < 8; i++) volume.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(
                        (i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
                    if (volume.min.y < 1.8f && volume.max.y > .02f && volume.min.x < .95f && volume.max.x > -.95f
                        && volume.min.z < 1.10f && volume.max.z > -.85f)
                        throw new InvalidDataException(placement.instance.name + ": ambient geometry enters the reserved player working region.");
                }
                Debug.Log($"[DrMole] Laboratory layout: 49 families, {LogicalInstanceCount} planned instances, {ComponentPlacementCount} component placements; player region clear. "
                    + "The floating worktop is a visual fitted to the gameplay bench.");
            }
        }

        public static List<Placement> Populate(Transform roomRoot)
        {
            if (roomRoot == null) throw new ArgumentNullException(nameof(roomRoot));
            var a = new Author(roomRoot);
            Shell(a);
            FrontAndStorage(a);
            var left = a.Station("LeftStation", "MeasurementStation", new Vector3(-2.15f, 0, 1.25f), 120, .58f, "C01");
            var right = a.Station("RightStation", "SampleStation", new Vector3(2.15f, 0, 1.25f), -120, .65f, "C02");
            var rear = a.Station("RearStation", "FiltrationStation", new Vector3(2.25f, 0, -1.20f), -90, .48f, "C03");
            Worktops(a, left, right, rear);
            ShelvesAndWash(a);
            BenchFurniture(a);
            a.Validate();
            return a.placements;
        }

        static void Shell(Author a)
        {
            for (int i = 0; i < 5; i++)
            {
                float along = -2.56f + i * 1.28f;
                a.Put("A01", "ShellNorth", a.Zone("ShellNorth"), new Vector3(along, 0, 3.23f), 180);
                a.Put("A01", "ShellSouth", a.Zone("ShellSouth"), new Vector3(along, 0, -3.23f));
                a.Put("A01", "ShellWest", a.Zone("ShellWest"), new Vector3(-3.23f, 0, along), 90);
                a.Put("A01", "ShellEast", a.Zone("ShellEast"), new Vector3(3.23f, 0, along), -90);
            }
            foreach (float x in new[] { -3.15f, 3.15f })
                foreach (float z in new[] { -3.15f, 3.15f })
                    a.Put("A02", z > 0 ? "ShellNorth" : "ShellSouth", a.Zone(z > 0 ? "ShellNorth" : "ShellSouth"), new Vector3(x, 0, z));
            foreach (float x in new[] { -1.28f, 1.28f }) a.Put("A02", "ShellNorth", a.Zone("ShellNorth"), new Vector3(x, 0, 3.14f));
            a.Put("A02", "ShellWest", a.Zone("ShellWest"), new Vector3(-3.14f, 0, 2.02f));
            a.Put("A02", "ShellEast", a.Zone("ShellEast"), new Vector3(3.14f, 0, 2.02f));
            for (int x = 0; x < 4; x++) for (int z = 0; z < 4; z++)
                a.Put("A05", "ShellFloor", a.Zone("ShellFloor"), new Vector3(-2.4f + x * 1.6f, -.02f, -2.4f + z * 1.6f));
            // Extend the outer edges into the wall thickness. Bevels otherwise reveal the sky at grazing angles.
            foreach (float x in new[] { -1.615f, 1.615f }) foreach (float z in new[] { -1.615f, 1.615f })
                a.Fit("A06", "ShellCeiling", a.Zone("ShellCeiling"), new Vector3(x, 3, z),
                    new Vector3(3.23f, .03f, 3.23f), note: "Perimeter overlaps the wall caps; underside remains at 3 metres.");
            foreach (float x in new[] { -2.4f, -1.6f, 2.4f }) a.Put("A03", "ShellNorth", a.Zone("ShellNorth"), new Vector3(x, 0, 3.1875f), 180);
            foreach (float z in new[] { -1.8f, -1.0f, -.2f }) a.Put("A03", "ShellWest", a.Zone("ShellWest"), new Vector3(-3.1875f, 0, z), 90);
            foreach (float z in new[] { -1.9f, -1.1f, .9f }) a.Put("A03", "ShellEast", a.Zone("ShellEast"), new Vector3(3.1875f, 0, z), -90);
            foreach (float x in new[] { -2.4f, -1.6f, 1.8f }) a.Put("A03", "ShellSouth", a.Zone("ShellSouth"), new Vector3(x, 0, -3.1875f));
            for (int i = 0; i < 6; i++)
            {
                float length = 6.4f / 6, along = -3.2f + (i + .5f) * length;
                a.Fit("A04", "ShellNorth", a.Zone("ShellNorth"), new Vector3(along, 0, 3.1825f), new Vector3(length, .08f, .035f), 180, "Continuous skirting span.");
                a.Fit("A04", "ShellWest", a.Zone("ShellWest"), new Vector3(-3.1825f, 0, along), new Vector3(length, .08f, .035f), 90, "Continuous skirting span.");
                a.Fit("A04", "ShellEast", a.Zone("ShellEast"), new Vector3(3.1825f, 0, along), new Vector3(length, .08f, .035f), -90, "Continuous skirting span.");
            }
            float southLength = 2.65f / 3;
            for (int i = 0; i < 3; i++) foreach (int side in new[] { -1, 1 })
                a.Fit("A04", "ShellSouth", a.Zone("ShellSouth"), new Vector3(side * (.55f + (i + .5f) * southLength), 0, -3.1825f),
                    new Vector3(southLength, .08f, .035f), note: "Skirting stops at the door jamb.");
            foreach (int side in new[] { -1, 1 })
            {
                string zone = side < 0 ? "ShellWest" : "ShellEast"; float yaw = side < 0 ? 90 : -90;
                float z = side < 0 ? .45f : .35f;
                a.Put("A07", zone, a.Zone(zone), new Vector3(side * 3.13f, 1.95f, z), yaw);
                a.Put("A08", zone, a.Zone(zone), new Vector3(side * 3.19f, 2.0f, z), yaw,
                    note: "Opaque distant view behind the window frame, just inside the solid wall; no exterior geometry.");
            }
            a.Put("A09", "ShellSouth", a.Zone("ShellSouth"), new Vector3(0, 0, -3.15f));
            a.Put("E01", "ShellSouth", a.Zone("ShellSouth"), new Vector3(2.45f, 2.58f, -3.18f));
            a.Put("E02", "ShellFloor", a.Zone("ShellFloor"), new Vector3(0, .001f, .25f));
            foreach (float x in new[] { -1.35f, 1.35f })
                a.Put("L01", "ShellCeiling", a.Zone("ShellCeiling"), new Vector3(x, 2.651f, .30f),
                    note: "Complete suspension height .349m reaches the 3m ceiling.");
        }

        static void FrontAndStorage(Author a)
        {
            var hood = a.Frame("FrontBank", "FumeHood", new Vector3(0, 0, 2.74f), 180); string family = a.Family("F11");
            a.Put("F11-a", "FrontBank", hood, Vector3.zero, family: family);
            a.Put("F11-b", "FrontBank", hood, new Vector3(0, 1.02f, .38f), family: family, primary: false,
                note: "Raised sash position from fixture audit; scene builder separates the pane.");
            a.Put("F11-c", "FrontBank", hood, new Vector3(0, 2.35f, 0), family: family, primary: false);
            a.Stirrer(hood);
            foreach (int side in new[] { -1, 1 })
            {
                a.Put("F02", "FrontBank", a.Zone("FrontBank"), new Vector3(side * 1.5f, 0, 2.88f), 180);
                a.Fit("F01", "FrontBank", a.Zone("FrontBank"), new Vector3(side * 2.2f, 0, 2.905f), new Vector3(.8f, .86f, .55f), 180,
                    "Delivered cabinet is wider/deeper than the planned module; fit closes adjacent module joins.");
                a.Fit("F04", "FrontBank", a.Zone("FrontBank"), new Vector3(side * 2.15f, 1.38f, 3.025f), new Vector3(.85f, .95f, .35f), 180,
                    "Wall cupboard fitted to the planned envelope; contents are not duplicated inside closed cabinetry.");
                a.Put("A10", "FrontBank", a.Zone("FrontBank"), new Vector3(side * 2.15f, .86f, 3.185f), 180);
                a.Put("P02", "FrontBank", a.Zone("FrontBank"), new Vector3(side * 1.98f, .86f, 3.07f), 180);
            }
            a.JarTray("FrontBank", "LeftReagentTray", new Vector3(-2.30f, .86f, 2.95f), 180);
            a.JarTray("FrontBank", "RightReagentTray", new Vector3(2.40f, .86f, 2.90f), 180);
            a.Rack("FrontBank", a.Zone("FrontBank"), new Vector3(-2.12f, .86f, 2.71f), 180);
            a.Specimen();
            foreach (float x in new[] { 1f, 1.8f, 2.6f })
                a.Fit("F01", "RearStorage", a.Zone("RearStorage"), new Vector3(x, 0, -2.905f), new Vector3(.8f, .86f, .55f),
                    note: "Three adjacent .8m modules form the rear service counter.");
            a.Put("A10", "RearStorage", a.Zone("RearStorage"), new Vector3(2.0f, .86f, -3.185f));
            a.Put("P06-organizer", "RearStorage", a.Zone("RearStorage"), new Vector3(.90f, .86f, -2.85f));
            a.JarTray("RearStorage", "RearReagentTray", new Vector3(2.60f, .86f, -3.02f), 0);
            a.Rack("RearStorage", a.Zone("RearStorage"), new Vector3(1.80f, .86f, -2.73f));
            a.Put("P07", "RearStorage", a.Zone("RearStorage"), new Vector3(1.24f, .86f, -2.75f), 12,
                note: "Spare PPE; character goggles are already part of their meshes.");
            a.Put("P07", "RearStorage", a.Zone("RearStorage"), new Vector3(2.20f, .86f, -2.75f), -10);
            a.Put("P09", "RearStorage", a.Zone("RearStorage"), new Vector3(2.20f, .86f, -3.02f), 8,
                note: "The only personal plant; laboratory apparatus remains the visual focus.");
            a.Put("P04", "RearStorage", a.Zone("RearStorage"), new Vector3(1.75f, .86f, -3.03f), -8);
            a.Put("P04", "RearStorage", a.Zone("RearStorage"), new Vector3(1.75f, .90f, -3.03f), 7);
            a.Put("F09", "RearStorage", a.Zone("RearStorage"), new Vector3(-1.46f, 1.55f, -3.15f));
            foreach (float x in new[] { -1.71f, -1.21f }) a.Put("P08", "RearStorage", a.Zone("RearStorage"), new Vector3(x, 1.01f, -3.08f));
            a.Put("P10", "ShellSouth", a.Zone("ShellSouth"), new Vector3(-.78f, 1.70f, -3.1825f));
            a.Put("P10", "ShellWest", a.Zone("ShellWest"), new Vector3(-3.1825f, 1.35f, -2.86f), 90);
            a.Put("P11", "ShellSouth", a.Zone("ShellSouth"), new Vector3(0, 2.40f, -3.154f));
        }

        static void Worktops(Author a, Transform left, Transform right, Transform rear)
        {
            a.Balance("LeftStation", left, new Vector3(-.07f, .58f, -.03f), 180);
            a.Put("P05", "LeftStation", left, new Vector3(.25f, .58f, -.14f), 180, .83f);
            a.Put("P06-dish", "LeftStation", left, new Vector3(.31f, .58f, .17f));
            a.Put("P15", "LeftStation", left, new Vector3(.10f, .58f, .20f));
            a.Put("P01", "LeftStation", left, new Vector3(-.07f, .655f, -.01f), 0, .37f,
                note: "A sealed specimen sits on the analytical balance pan, inside the shield.");
            a.MovingProp(a.Put("P02", "LeftStation", left, new Vector3(0, .58f, -.19f), uniformScale: .54f), "CatchFlask");
            a.Put("M05", "RightStation", right, new Vector3(.265f, .65f, .072f), 180,
                note: "Closed centrifuge only; controls face the working researcher.");
            a.Pipettes(right, .65f);
            a.Rack("RightStation", right, new Vector3(-.10f, .65f, -.20f), 180);
            a.Put("P14", "RightStation", right, new Vector3(-.16f, .65f, -.125f), uniformScale: .48f,
                note: "Open receiving beaker beside the rabbit's pipette dock.");
            a.Put("P05", "RightStation", right, new Vector3(.30f, .65f, -.17f), 180, .70f);
            a.Filtration(rear, .48f);
            a.Rack("RearStation", rear, new Vector3(.26f, .48f, .19f), 180);
            a.Put("P05", "RearStation", rear, new Vector3(.28f, .48f, -.145f), 180, .75f);
            a.Put("P06-dish", "RearStation", rear, new Vector3(-.055f, .48f, -.140f),
                Quaternion.identity, new Vector3(1f,1.2f,.83f));
            a.Put("P02", "RearStation", rear, new Vector3(-.073f, .4848f, -.140f), uniformScale: .49f,
                note: "Mixing flask on the dish's 4.8mm interior floor, clear of the resting paw.").stationProp = "MixingFlask";
            a.Put("A10", "RearStation", a.Zone("RearStation"), new Vector3(3.185f, .48f, -1.20f), -90);
        }

        static void ShelvesAndWash(Author a)
        {
            var wash = a.Frame("WashBay", "WashSink", new Vector3(-2.86f, 0, -1.20f), 90); string family = a.Family("F10");
            a.Put("F10-a", "WashBay", wash, Vector3.zero, family: family);
            a.Put("F10-b", "WashBay", wash, new Vector3(0, .9f, -.235f), family: family, primary: false);
            a.Put("F10-c", "WashBay", wash, new Vector3(-.35f, .9f, -.208f), family: family, primary: false,
                note: "Mount is on the rear-left rim corner; bowl and nozzles clear the wall.");
            foreach (float z in new[] { -2.025f, -.375f })
            {
                a.Fit("F01", "WashBay", a.Zone("WashBay"), new Vector3(-2.905f, 0, z), new Vector3(.8f, .86f, .55f), 90,
                    "Cabinet end meets sink side at the measured .85m sink width.");
                a.Put("A10", "WashBay", a.Zone("WashBay"), new Vector3(-3.185f, .9f, z), 90);
            }
            a.JarTray("WashBay", "WashReagentTray", new Vector3(-3.00f, .86f, -2.025f), 90);
            a.Rack("WashBay", a.Zone("WashBay"), new Vector3(-2.74f, .86f, -2.025f), 90);
            a.Put("P07", "WashBay", a.Zone("WashBay"), new Vector3(-2.75f, .86f, -.375f), 90);
            var drying = a.Frame("WashBay", "DryingRack", new Vector3(-3.09f, 1.39f, -1.20f), 90);
            a.Put("P12", "WashBay", drying, Vector3.zero);
            // The two drying vessels are drawn from the standalone inventory, not extra instances.
            Vector3 peg = new Vector3(0, .165f, .184f).normalized;
            Quaternion inverted = Quaternion.FromToRotation(Vector3.up, -peg);
            a.Put("P14", "WashBay", drying, new Vector3(-.145f, .40f, .102f) + peg * .025f,
                inverted, Vector3.one, note: "Inverted over a drying peg; counted among three standalone beakers.");
            a.Put("P02", "WashBay", drying, new Vector3(.145f, .40f, .102f) + peg * .169f,
                inverted, Vector3.one, note: "Inverted flask neck inserted 71mm over the other peg; the tip clears the modeled inner cavity floor. Counted among eight standalone flasks.");

            string[] zones = { "WashBay", "WashBay", "RearStation", "RearStorage" };
            var shelves = new[] {
                a.Frame("WashBay", "UpperWashShelf", new Vector3(-3.075f, 1.30f, -2.025f), 90),
                a.Frame("WashBay", "LowerWashShelf", new Vector3(-3.075f, 1.00f, .05f), 90),
                a.Frame("RearStation", "FiltrationShelf", new Vector3(3.075f, 1.05f, -1.20f), -90),
                a.Frame("RearStorage", "ServiceShelf", new Vector3(1.80f, 1.25f, -3.075f)) };
            // Measured top planes after source mesh envelope normalization.
            const float lowerShelf = .181591f, upperShelf = .659716f;
            for (int i = 0; i < shelves.Length; i++)
            {
                a.Put("F03", zones[i], shelves[i], Vector3.zero);
                a.Put("P01", zones[i], shelves[i], new Vector3(-.32f, lowerShelf, .01f));
                if (i != 1) a.Put("P01", zones[i], shelves[i], new Vector3(.32f, upperShelf, .01f), 8);
                if (i != 1) a.Put("P02", zones[i], shelves[i], i == 0 || i == 3 ? new Vector3(.20f, lowerShelf, .01f) : new Vector3(-.12f, upperShelf, .01f));
            }
            a.Put("P04", "WashBay", shelves[0], new Vector3(-.18f, upperShelf, .016f), -10, .84f);
            a.Put("P04", "RearStorage", shelves[3], new Vector3(-.18f, upperShelf, .016f), 8, .84f);
            a.Put("P15", "WashBay", shelves[1], new Vector3(.20f, lowerShelf, .01f));
            a.Put("P15", "RearStation", shelves[2], new Vector3(-.36f, upperShelf, .01f));
            a.Put("P14", "WashBay", shelves[1], new Vector3(.33f, upperShelf, .01f));
            string roundFamily = a.Family("P16");
            a.Put("P16-support", "RearStation", shelves[2], new Vector3(.14f, lowerShelf, .01f), family: roundFamily);
            a.Put("P16-flask", "RearStation", shelves[2], new Vector3(.14f, lowerShelf, .01f), family: roundFamily, primary: false,
                note: "Common base origin with fitted annular support; spherical bottom is supported.");
        }

        static void BenchFurniture(Author a)
        {
            var root = a.Zone("BenchSurround");
            a.Put("F07", "BenchSurround", root, new Vector3(0, -.10f, .325f),
                note: "Top is bench-local Y0; this separate dynamic anchor must follow the existing active bench and hide for physical-table MR.");
            foreach (float x in new[] { -.5625f, .5625f })
                a.Put("F08", "BenchSurround", root, new Vector3(x, -.12f, 0),
                    note: "Side pod meets the .90m active top edge and has no collider.");

            // F07 has a bottom-centered origin. Its enamel top lands exactly on the tool resting plane.
            const float thickness = .048f;
            a.Fit("F07", "FloatingWorktop", a.Zone("FloatingWorktop"), new Vector3(0, -thickness, 0),
                new Vector3(DrMole.Presentation.BenchController.Width, thickness, DrMole.Presentation.BenchController.Depth),
                note: "Immersive VR center worktop. Reuses the surround's enamel face and blue edge at gameplay scale.");
        }

        static Transform Group(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var result = new GameObject(name).transform; result.SetParent(parent, false);
            result.localPosition = position; result.localRotation = rotation; return result;
        }

        static Vector3 Point(float[] value)
        {
            if (value == null || value.Length != 3) throw new InvalidDataException("Expected a measured XYZ point.");
            return new Vector3(value[0], value[1], value[2]);
        }
    }
}
