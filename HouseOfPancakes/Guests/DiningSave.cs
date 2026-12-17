using Meitou.Simulation;

namespace HouseOfPancakes.Guests;

/// <summary>
/// The guests in a save: the pacing, then each group and each guest. Format 1 (save 3) held who sat where; 2 (save 4) adds the orders; 3 (save 5)
/// the chair or floor seat each guest sits on.
/// </summary>
public static class DiningSave
{
    /// <summary>
    /// The newest format.
    /// </summary>
    public const int Version = 4;

    /// <summary>
    /// Writes the guests.
    /// </summary>
    public static void Write(BinaryWriter writer, Dining dining)
    {
        writer.Write(dining.NextGroupAt);
        writer.Write(dining.PausedUntil);
        writer.Write(dining.Serial);
        writer.Write(dining.Parties.Count);
        foreach (var party in dining.Parties.OrderBy(p => p.Tag, StringComparer.Ordinal)) WriteParty(writer, party);

        writer.Write(dining.Guests.Count);
        foreach (var guest in dining.Guests.OrderBy(g => g.Who.Value)) WriteGuest(writer, guest);

        writer.Write(dining.OutsideDay);
        writer.Write(dining.ResidentsNext);
    }

    /// <summary>
    /// Reads guests written in format <paramref name="version"/> into <paramref name="dining"/>.
    /// </summary>
    public static void Read(BinaryReader reader, Dining dining, int version)
    {
        dining.NextGroupAt = reader.ReadDouble();
        dining.PausedUntil = reader.ReadDouble();
        dining.Serial = reader.ReadInt32();
        int parties = reader.ReadInt32();
        for (int i = 0; i < parties; i++) dining.Restore(ReadParty(reader));

        int guests = reader.ReadInt32();
        for (int i = 0; i < guests; i++) dining.Restore(ReadGuest(reader, version));
        if (version < 4) return;

        dining.OutsideDay = reader.ReadInt32();
        dining.ResidentsNext = reader.ReadBoolean();
    }

    /// <summary>
    /// Writes one group.
    /// </summary>
    static void WriteParty(BinaryWriter writer, Party party)
    {
        writer.Write(party.Tag);
        writer.Write(party.Kind);
        writer.Write(party.Stand);
        writer.Write(party.SentAt);
        writer.Write(party.Enlisted);
        writer.Write(party.ArrivedAt);
        writer.Write(party.Table ?? "");
        writer.Write(party.SeatedAt);
    }

    /// <summary>
    /// Reads one group.
    /// </summary>
    static Party ReadParty(BinaryReader reader)
    {
        var party = new Party { Tag = reader.ReadString(), Kind = reader.ReadString(), Stand = reader.ReadString(), SentAt = reader.ReadDouble() };
        party.Enlisted = reader.ReadBoolean();
        party.ArrivedAt = reader.ReadDouble();
        string table = reader.ReadString();
        party.Table = table.Length > 0 ? table : null;
        party.SeatedAt = reader.ReadDouble();
        return party;
    }

    /// <summary>
    /// Writes one guest.
    /// </summary>
    static void WriteGuest(BinaryWriter writer, Guest guest)
    {
        writer.Write(guest.Who.Value);
        writer.Write(guest.Party);
        writer.Write(guest.Place);
        writer.Write((byte)guest.Phase);
        writer.Write(guest.ReadyAt);
        writer.Write(guest.Order ?? "");
        writer.Write(guest.OrderedAt);
        writer.Write(guest.ServedAt);
        writer.Write(guest.Fresh);
        writer.Write(guest.EatenAt);
        writer.Write(guest.Chair ?? "");
        writer.Write(guest.Spot);
    }

    /// <summary>
    /// Reads one guest; one from format 1 has not ordered, one from format 2 sits on the floor at its place.
    /// </summary>
    static Guest ReadGuest(BinaryReader reader, int version)
    {
        var who = new LastingId(reader.ReadUInt64());
        var guest = new Guest { Who = who, Party = reader.ReadString(), Place = reader.ReadInt32(), Phase = (GuestPhase)reader.ReadByte() };
        if (version < 2) return guest;

        guest.ReadyAt = reader.ReadInt64();
        string order = reader.ReadString();
        guest.Order = order.Length > 0 ? order : null;
        guest.OrderedAt = reader.ReadDouble();
        guest.ServedAt = reader.ReadDouble();
        guest.Fresh = reader.ReadBoolean();
        guest.EatenAt = reader.ReadInt64();
        if (version < 3) return guest;

        string chair = reader.ReadString();
        guest.Chair = chair.Length > 0 ? chair : null;
        guest.Spot = reader.ReadInt32();
        return guest;
    }
}
