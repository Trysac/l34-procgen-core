using System;
using System.Collections.Generic;
using System.Globalization;
using Seedworks.Core;
using Seedworks.Json;

namespace Seedworks.Generators;

/// <summary>building.floorplan (spec §11): module placements for a multi-floor building.</summary>
internal sealed class BuildingFloorplan : Generator
{
    private static readonly string[] RoomTypes = { "living", "kitchen", "dining", "bedroom", "bath", "storage", "workshop", "office", "common", "guard", "lookout" };
    private static readonly (string Type, int Area)[] DefaultRooms = { ("living", 8), ("kitchen", 4), ("bath", 2), ("bedroom", 6), ("bedroom", 4) };

    private const int MFloor = 0, MWall = 1, MWindow = 2, MDoor = 3, MCorner = 4, MStairs = 5, MRoofFlat = 6, MRoofEdge = 7;

    private sealed record Opt(int W, int H, int Floors, int Entrance, (string Type, int Area)[] Rooms);

    public override string Id => "building.floorplan";

    public override object Parse(Params p)
    {
        int w = p.Int("w", 8, 5, 32), h = p.Int("h", 6, 5, 32), floors = p.Int("floors", 2, 1, 4);
        string side = p.Enum("entrance_side", "S", "N", "E", "S", "W");
        var rooms = DefaultRooms;
        var raw = p.Raw("rooms");
        if (raw is not null)
        {
            var parsed = ParseRooms(raw);
            if (parsed is null) p.Error("rooms", "invalid"); else rooms = parsed;
        }
        var echo = JsonValue.NewArray();
        foreach (var (t, a) in rooms) echo.Add(JsonValue.NewObject().Set("type", t).Set("min_area", a));
        p.Echo("rooms", echo);
        return new Opt(w, h, floors, Dir.Parse(side), rooms);
    }

    private static (string, int)[]? ParseRooms(JsonValue raw)
    {
        if (raw.Kind != JsonKind.Array || raw.Items!.Count < 1 || raw.Items.Count > 32) return null;
        var list = new List<(string, int)>();
        foreach (var it in raw.Items)
        {
            if (it.Kind != JsonKind.Object || it.Members!.Count != 2) return null;
            var t = it.Get("type"); var a = it.Get("min_area");
            if (t is null || a is null || t.Kind != JsonKind.String || Array.IndexOf(RoomTypes, t.Str) < 0) return null;
            if (a.Kind != JsonKind.Int || a.Int < 1 || a.Int > 256) return null;
            list.Add((t.Str!, (int)a.Int));
        }
        return list.ToArray();
    }

    private sealed class RoomSlot
    {
        public int Index, Floor, Region, Len, Start;
    }

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        int w = o.W, h = o.H, n = w * h;
        bool vertical = o.Entrance == 0 || o.Entrance == 2;
        int hall = vertical ? rng.Range(2, w - 3) : rng.Range(2, h - 3);
        int len = vertical ? h : w;
        int depthA = hall, depthB = (vertical ? w : h) - hall - 1;
        int stairsPos = o.Floors > 1 ? rng.Range(1, len - 2) : -1;

        // Assignment.
        var slots = new List<RoomSlot>();
        int f = 0, remA = len, remB = len;
        for (int i = 0; i < o.Rooms.Length; i++)
        {
            int area = o.Rooms[i].Area;
            int needA = (area + depthA - 1) / depthA, needB = (area + depthB - 1) / depthB;
            while (true)
            {
                int first = remB > remA ? 1 : 0;
                int region = -1;
                for (int k = 0; k < 2; k++)
                {
                    int reg = k == 0 ? first : 1 - first;
                    int need = reg == 0 ? needA : needB;
                    int rem = reg == 0 ? remA : remB;
                    if (need <= rem) { region = reg; break; }
                }
                if (region >= 0)
                {
                    int need = region == 0 ? needA : needB;
                    if (region == 0) remA -= need; else remB -= need;
                    slots.Add(new RoomSlot { Index = i, Floor = f, Region = region, Len = need });
                    break;
                }
                f++;
                remA = len; remB = len;
                if (f == o.Floors)
                {
                    r.Contradiction();
                    r.Stat("rooms_placed", slots.Count);
                    return;
                }
            }
        }
        // Slack and layout.
        for (int fl = 0; fl < o.Floors; fl++)
        {
            for (int reg = 0; reg < 2; reg++)
            {
                var group = slots.FindAll(s => s.Floor == fl && s.Region == reg);
                int used = 0;
                foreach (var s in group) used += s.Len;
                if (group.Count > 0)
                {
                    for (int u = 0; u < len - used; u++) group[rng.Below(group.Count)].Len++;
                }
                int pos = 0;
                foreach (var s in group) { s.Start = pos; pos += s.Len; }
            }
        }
        // Labels and rectangles.
        var labels = new byte[o.Floors][];
        for (int fl = 0; fl < o.Floors; fl++) labels[fl] = new byte[n];
        var rects = new Rect[o.Rooms.Length];
        foreach (var s in slots)
        {
            Rect rc;
            if (vertical) rc = s.Region == 0 ? new Rect(0, s.Start, depthA, s.Len) : new Rect(hall + 1, s.Start, depthB, s.Len);
            else rc = s.Region == 0 ? new Rect(s.Start, 0, s.Len, depthA) : new Rect(s.Start, hall + 1, s.Len, depthB);
            rects[s.Index] = rc;
            for (int y = rc.Y; y < rc.Y + rc.H; y++)
                for (int x = rc.X; x < rc.X + rc.W; x++) labels[s.Floor][(y * w) + x] = (byte)(s.Index + 1);
        }
        int stairsCell = -1;
        if (stairsPos >= 0)
        {
            stairsCell = vertical ? (stairsPos * w) + hall : (hall * w) + stairsPos;
            for (int fl = 0; fl < o.Floors; fl++) labels[fl][stairsCell] = 255;
        }
        // Doors (canonical edge = cell + E/S side).
        var doors = new HashSet<long>();
        var ordered = new List<RoomSlot>(slots);
        ordered.Sort((a, b) => a.Index.CompareTo(b.Index));
        foreach (var s in ordered)
        {
            int i = rng.Below(s.Len);
            int along = s.Start + i;
            int cx, cy, rot;
            if (vertical) { cy = along; cx = s.Region == 0 ? hall - 1 : hall; rot = 1; }
            else { cx = along; cy = s.Region == 0 ? hall - 1 : hall; rot = 2; }
            doors.Add(EdgeKey(s.Floor, (cy * w) + cx, rot));
        }
        // Entrance.
        int ex, ey;
        switch (o.Entrance)
        {
            case 0: ex = hall; ey = 0; break;
            case 2: ex = hall; ey = h - 1; break;
            case 3: ex = 0; ey = hall; break;
            default: ex = w - 1; ey = hall; break;
        }
        int windows = 0;
        for (int fl = 0; fl < o.Floors; fl++)
        {
            var lab = labels[fl];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int ci = (y * w) + x;
                    r.Placements.Add(new Placement(MFloor, x, y, fl, 0));
                    for (int d = 0; d < 4; d++)
                    {
                        bool boundary = d switch { 0 => y == 0, 1 => x == w - 1, 2 => y == h - 1, _ => x == 0 };
                        if (!boundary) continue;
                        int module;
                        if (fl == 0 && x == ex && y == ey && d == o.Entrance) module = MDoor;
                        else if (lab[ci] >= 1 && lab[ci] <= 254) { module = rng.Bounded(100) < 40 ? MWindow : MWall; if (module == MWindow) windows++; }
                        else module = MWall;
                        r.Placements.Add(new Placement(module, x, y, fl, d));
                    }
                }
            }
        }
        int interiorDoors = 0;
        for (int fl = 0; fl < o.Floors; fl++)
        {
            var lab = labels[fl];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int ci = (y * w) + x;
                    if (x + 1 < w) interiorDoors += Interior(r, doors, lab, fl, x, y, ci, ci + 1, 1);
                    if (y + 1 < h) interiorDoors += Interior(r, doors, lab, fl, x, y, ci, ci + w, 2);
                }
            }
            if (stairsCell >= 0 && fl < o.Floors - 1) r.Placements.Add(new Placement(MStairs, stairsCell % w, stairsCell / w, fl, vertical ? 0 : 1));
            r.Placements.Add(new Placement(MCorner, 0, 0, fl, 0));
            r.Placements.Add(new Placement(MCorner, w - 1, 0, fl, 1));
            r.Placements.Add(new Placement(MCorner, w - 1, h - 1, fl, 2));
            r.Placements.Add(new Placement(MCorner, 0, h - 1, fl, 3));
        }
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                r.Placements.Add(new Placement(edge ? MRoofEdge : MRoofFlat, x, y, o.Floors, 0));
            }
        }
        var layers = JsonValue.NewObject().Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(labels[0])));
        for (int fl = 1; fl < o.Floors; fl++) layers.Set("floor" + fl.ToString(CultureInfo.InvariantCulture), Result.Layer("u8-rle-base64", Rle.U8(labels[fl])));
        var legend = JsonValue.NewObject().Set("0", "circulation").Set("255", "stairs");
        r.SetGrid(w, h, legend, layers);
        int floorsUsed = 0;
        foreach (var s in ordered)
        {
            var rc = rects[s.Index];
            r.Nodes.Add(new Seedworks.Core.Node(s.Index + 1, rc.X, rc.Y, rc.W, rc.H, s.Floor, new List<string> { o.Rooms[s.Index].Type }));
            r.Edges.Add(new Edge(s.Index + 1, 100 + s.Floor, "door", null));
            floorsUsed = Math.Max(floorsUsed, s.Floor + 1);
        }
        for (int fl = 0; fl < o.Floors; fl++)
        {
            var hr = vertical ? new Rect(hall, 0, 1, h) : new Rect(0, hall, w, 1);
            r.Nodes.Add(new Seedworks.Core.Node(100 + fl, hr.X, hr.Y, hr.W, hr.H, fl, new List<string> { "hall" }));
            if (fl + 1 < o.Floors) r.Edges.Add(new Edge(100 + fl, 101 + fl, "stairs", null));
        }
        r.Marker("entrance", ex, ey);
        r.Stat("rooms", o.Rooms.Length);
        r.Stat("floors_used", floorsUsed);
        r.Stat("windows", windows);
        r.Stat("interior_doors", interiorDoors);
        r.Stat("placements", r.Placements.Count);
        r.Stat("stairs", o.Floors - 1);
    }

    private static long EdgeKey(int floor, int cell, int rot) => ((long)floor << 40) | ((long)cell << 4) | (uint)rot;

    private static int Interior(Result r, HashSet<long> doors, byte[] lab, int fl, int x, int y, int a, int b, int rot)
    {
        int la = lab[a], lb = lab[b];
        if (la == lb) return 0;
        bool ca = la == 0 || la == 255, cb = lb == 0 || lb == 255;
        if (ca && cb) return 0;
        bool door = doors.Contains(EdgeKey(fl, a, rot));
        r.Placements.Add(new Placement(door ? MDoor : MWall, x, y, fl, rot));
        return door ? 1 : 0;
    }
}
