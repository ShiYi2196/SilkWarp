using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace SilksongCollectibleMap
{
    internal sealed class TerrainTileRecord
    {
        public int Row, Col, X, Y, W, H;
        public string File;
    }

    internal sealed class RoomRecord
    {
        public int Id, Rx, Ry, X, Y, W, H, Tw, Th;
        public float OriginX, OriginY;
        public string SceneLower, RawScene, Zh, En, EntryGate;
        public bool IsMain;
        public List<BenchRecord> Benches;
        public List<TransitionRecord> Transitions;
    }

    internal sealed class BenchRecord
    {
        public string Name;
        public float Lx, Ly, Mx, My, SafeX, SafeY;
    }

    internal sealed class TransitionRecord
    {
        public string TargetLower, TargetRaw;
        public float Mx, My;
        public bool IsDoor;
    }

    internal sealed class PanelRecord
    {
        public string Zh, En;
        public int X, Y, W, H;
    }

    internal sealed class ZoneLabelRecord
    {
        public string Zh, En;
        public float Mx, My;
        public byte R, G, B;
    }

    internal sealed class TerrainIndex
    {
        public string CatalogHash;
        public int SchemaVersion, TileScale, ImgW, ImgH, Ox, Oy;
        public List<TerrainTileRecord> Tiles;
        public List<RoomRecord> Rooms = new List<RoomRecord>();
        public List<ZoneLabelRecord> Zones = new List<ZoneLabelRecord>();
        public List<PanelRecord> Panels = new List<PanelRecord>();
        private ushort[] owners;

        public static TerrainIndex Read(string directory, string hash)
        {
            var index = JsonConvert.DeserializeObject<TerrainIndex>(File.ReadAllText(Path.Combine(directory, "terrain_index.json")));
            if (index == null || index.SchemaVersion != TerrainCacheBuilder.CurrentSchemaVersion || index.CatalogHash != hash ||
                index.Rooms.Count == 0 || index.Tiles.Count == 0 || index.ImgW <= 0 || index.ImgH <= 0)
                throw new InvalidDataException("Invalid map index");
            using (var input = File.OpenRead(Path.Combine(directory, "room_owner.rle")))
                index.owners = FogMaskCodec.DecodeRoomOwnerRle(input, index.ImgW, index.ImgH, out _, out _);
            if (index.owners == null) throw new InvalidDataException("Invalid room grid");
            return index;
        }

        public bool TryPick(float mapX, float mapY, string currentScene, out Destination point)
        {
            point = default;
            if (!(mapX >= 0 && mapX < ImgW && mapY >= 0 && mapY < ImgH)) return false;
            int column = (int)mapX;
            int row = ImgH - 1 - (int)mapY;
            int owner = owners[row * ImgW + column];
            if (owner == 0 || owner > Rooms.Count) return false;
            var room = Rooms[owner - 1];
            if (room.Id != owner - 1 || string.IsNullOrEmpty(room.RawScene)) return false;
            if (string.IsNullOrEmpty(room.EntryGate) && !string.Equals(currentScene, room.RawScene, StringComparison.OrdinalIgnoreCase)) return false;
            int localX = column + Ox - room.Rx;
            int localY = row + Oy - room.Ry;
            if (localX < 1 || localX >= room.Tw - 1 || localY < 1 || localY >= room.Th - 1) return false;
            if (row + 1 >= ImgH) return false;
            if (owners[(row + 1) * ImgW + column] != owner)
            {
                if (row == 0 || owners[(row - 1) * ImgW + column] != owner) return false;
                row--;
                localY--;
            }
            if (localY < 1) return false;
            point = new Destination(room, column + 0.5f, ImgH - row - 1f,
                localX + 0.5f + room.OriginX, localY + 1f + room.OriginY);
            return true;
        }
    }

    internal readonly struct Destination
    {
        public readonly RoomRecord Room;
        public readonly float MapX, MapY, WorldX, WorldY;

        public Destination(RoomRecord room, float mapX, float mapY, float worldX, float worldY)
        {
            Room = room;
            MapX = mapX;
            MapY = mapY;
            WorldX = worldX;
            WorldY = worldY;
        }
    }
}
