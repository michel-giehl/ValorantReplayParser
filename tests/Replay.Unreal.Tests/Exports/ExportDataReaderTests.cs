using System.Buffers.Binary;
using Replay.Encoding.Archives;
using Replay.Encoding.Net;
using Replay.Models.Errors;
using Replay.Models.Net;
using Replay.Unreal.Exports;

namespace Replay.Unreal.Tests.Exports;

public class ExportDataReaderTests
{
    [Test]
    public void ReadNetFieldExports_RegistersExportedGroup()
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer => AddGroup(writer, 11, "/Game/Test.Test_C", 3, addField: false));

        new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports();

        var group = cache.GetExportGroup(11);
        Assert.Multiple(() =>
        {
            Assert.That(group.PathName, Is.EqualTo("/Game/Test.Test_C"));
            Assert.That(group.PathNameIndex, Is.EqualTo(11));
            Assert.That(group.NetFieldExportsLength, Is.EqualTo(3));
            Assert.That(cache.ExportGroupsByPath[group.PathName], Is.SameAs(group));
        });
    }

    [TestCase(65537u)]
    [TestCase(uint.MaxValue)]
    public void ReadNetFieldExports_RejectsOversizedGroupBeforeRegistration(uint groupLength)
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer => AddGroup(writer, 11, "/Game/Test.Test_C", groupLength, addField: false));

        var exception = Assert.Throws<InvalidReplayDataException>(() =>
            new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports());

        Assert.That(exception!.Message, Does.Contain(groupLength.ToString()));
        Assert.That(cache.ExportGroupsByPath, Is.Empty);
        Assert.That(cache.ExportGroupsByPathIndex, Is.Empty);
    }

    [Test]
    public void ReadNetFieldExports_AcceptsGroupAtAllocationLimit()
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer => AddGroup(writer, 11, "/Game/Test.Test_C", 65536, addField: false));

        new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports();

        Assert.That(cache.GetExportGroup(11).NetFieldExports, Has.Length.EqualTo(65536));
    }

    [Test]
    public void ReadNetFieldExports_StoresExportByHandle()
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer => AddGroup(writer, 11, "/Game/Test.Test_C", 3, addField: true));

        new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports();

        var netFieldExport = cache.GetExportGroup(11).NetFieldExports[2];
        Assert.Multiple(() =>
        {
            Assert.That(netFieldExport, Is.Not.Null);
            Assert.That(netFieldExport!.Handle, Is.EqualTo(2));
            Assert.That(netFieldExport.CompatibleChecksum, Is.EqualTo(0xAABBCCDD));
            Assert.That(netFieldExport.Name, Is.EqualTo("FieldName"));
        });
    }

    [Test]
    public void ReadNetFieldExports_ExistingPathIndexUpdatesGroup()
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer =>
            {
                AddGroup(writer, 11, "/Game/Test.Test_C", 3, addField: false);
                AddExistingGroupField(writer, 11, handle: 1, name: "LaterField");
            },
            exportCount: 2);

        new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports();

        var group = cache.GetExportGroup(11);
        Assert.That(group.NetFieldExports[1]?.Name, Is.EqualTo("LaterField"));
    }

    [Test]
    public void ReadNetFieldExports_ReportsChangedGroupsOncePerRead()
    {
        var cache = new NetGuidCache();
        var changedGroups = new List<NetFieldExportGroup>();
        var bytes = BuildNetFieldExports(
            writer =>
            {
                AddGroup(writer, 11, "/Game/Test.Test_C", 3, addField: true);
                AddExistingGroupField(writer, 11, handle: 1, name: "LaterField");
            },
            exportCount: 2);

        new ExportDataReader(
            new FBinaryArchive(bytes),
            cache,
            exportGroupChanged: changedGroups.Add).ReadNetFieldExports();

        Assert.Multiple(() =>
        {
            Assert.That(changedGroups, Has.Count.EqualTo(1));
            Assert.That(changedGroups[0].PathName, Is.EqualTo("/Game/Test.Test_C"));
            Assert.That(changedGroups[0].NetFieldExports[1]?.Name, Is.EqualTo("LaterField"));
            Assert.That(changedGroups[0].NetFieldExports[2]?.Name, Is.EqualTo("FieldName"));
        });
    }

    [Test]
    public void ReadNetFieldExports_ReExportedGroupExpandsWithoutLosingExistingField()
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer =>
            {
                writer.WriteIntPacked(11);
                writer.WriteIntPacked(1);
                writer.WriteFString("/Game/Test.Test_C");
                writer.WriteIntPacked(2);
                AddNetFieldExport(writer, handle: 1, name: "ExistingField");

                writer.WriteIntPacked(11);
                writer.WriteIntPacked(1);
                writer.WriteFString("/Game/Test.Test_C");
                writer.WriteIntPacked(4);
                AddNetFieldExport(writer, handle: 3, name: "ExpandedField");
            },
            exportCount: 2);

        new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports();

        var group = cache.GetExportGroup(11);
        Assert.Multiple(() =>
        {
            Assert.That(group.NetFieldExportsLength, Is.EqualTo(4));
            Assert.That(group.NetFieldExports[1]?.Name, Is.EqualTo("ExistingField"));
            Assert.That(group.NetFieldExports[3]?.Name, Is.EqualTo("ExpandedField"));
        });
    }

    [Test]
    public void ReadNetFieldExports_UnknownPathIndexThrowsInvalidReplayDataException()
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer =>
            {
                writer.WriteIntPacked(42);
                writer.WriteIntPacked(0);
            });

        var exception = Assert.Throws<InvalidReplayDataException>(() =>
            new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports());

        Assert.That(exception!.Message, Does.Contain("unknown path index 42"));
    }

    [Test]
    public void ReadNetFieldExports_InvalidHandleIsIgnored()
    {
        var cache = new NetGuidCache();
        var bytes = BuildNetFieldExports(
            writer =>
            {
                writer.WriteIntPacked(11);
                writer.WriteIntPacked(1);
                writer.WriteFString("/Game/Test.Test_C");
                writer.WriteIntPacked(1);
                AddNetFieldExport(writer, handle: 2, name: "OutOfRangeField");
            });

        Assert.DoesNotThrow(() =>
            new ExportDataReader(new FBinaryArchive(bytes), cache).ReadNetFieldExports());
        Assert.That(cache.GetExportGroup(11).NetFieldExports, Is.All.Null);
    }

    [Test]
    public void ReadExportGuids_RegistersExportedPath()
    {
        var cache = new NetGuidCache();
        var payload = BuildNetGuidPayload(17, "/Game/Test.Test_C");
        var bytes = new BitWriter();
        bytes.WriteIntPacked(1);
        bytes.WriteInt32(payload.Length);
        bytes.WriteBytes(payload);

        var exported = new List<(uint Guid, string Path, uint Outer)>();
        new ExportDataReader(new FBinaryArchive(bytes.ToArray()), cache,
            netGuidExported: (guid, path, outer) => exported.Add((guid, path, outer.Value))).ReadExportGuids();

        Assert.Multiple(() =>
        {
            Assert.That(cache.TryGetPath(17, out var pathName), Is.True);
            Assert.That(pathName, Is.EqualTo("/Game/Test.Test_C"));
            Assert.That(exported, Is.EqualTo(new[] { (17u, "/Game/Test.Test_C", 0u) }));
        });
    }

    [Test]
    public void ReadExportGuids_NegativePayloadSize_Throws()
    {
        var cache = new NetGuidCache();
        var bytes = new BitWriter();
        bytes.WriteIntPacked(1);
        bytes.WriteInt32(-1);

        Assert.Throws<InvalidReplayDataException>(() =>
            new ExportDataReader(new FBinaryArchive(bytes.ToArray()), cache).ReadExportGuids());
    }

    [Test]
    public void ReadExportGuids_TrailingPayloadDataThrows()
    {
        var cache = new NetGuidCache();
        byte[] payload = [.. BuildNetGuidPayload(17, "/Game/Test.Test_C"), 0xFF];
        var bytes = new BitWriter();
        bytes.WriteIntPacked(1);
        bytes.WriteInt32(payload.Length);
        bytes.WriteBytes(payload);

        var exception = Assert.Throws<ArchiveReadException>(() =>
            new ExportDataReader(new FBinaryArchive(bytes.ToArray()), cache).ReadExportGuids());

        Assert.That(exception!.ErrorCode, Is.EqualTo(ArchiveErrorCode.UnexpectedTrailingData));
    }

    private static byte[] BuildNetFieldExports(Action<BitWriter> writeExports, uint exportCount = 1)
    {
        var bytes = new BitWriter();
        bytes.WriteIntPacked(exportCount);
        writeExports(bytes);
        return bytes.ToArray();
    }

    private static void AddGroup(
        BitWriter bytes,
        uint pathNameIndex,
        string pathName,
        uint groupLength,
        bool addField)
    {
        bytes.WriteIntPacked(pathNameIndex);
        bytes.WriteIntPacked(1);
        bytes.WriteFString(pathName);
        bytes.WriteIntPacked(groupLength);

        if (addField)
        {
            AddNetFieldExport(bytes, 2, "FieldName");
        }
        else
        {
            bytes.WriteByte(0);
        }
    }

    private static void AddExistingGroupField(BitWriter bytes, uint pathNameIndex, uint handle, string name)
    {
        bytes.WriteIntPacked(pathNameIndex);
        bytes.WriteIntPacked(0);
        AddNetFieldExport(bytes, handle, name);
    }

    private static void AddNetFieldExport(BitWriter bytes, uint handle, string name)
    {
        bytes.WriteByte(1);
        bytes.WriteIntPacked(handle);
        bytes.WriteUInt32(0xAABBCCDD);
        bytes.WriteByte(0);
        bytes.WriteFString(name);
        bytes.WriteInt32(0);
    }

    private static byte[] BuildNetGuidPayload(uint netGuid, string pathName)
    {
        var bytes = new BitWriter();
        bytes.WriteIntPacked(netGuid);
        bytes.WriteByte((byte)ExportFlags.HasPath);
        bytes.WriteIntPacked(0);
        bytes.WriteFString(pathName);
        return bytes.ToArray();
    }
}
