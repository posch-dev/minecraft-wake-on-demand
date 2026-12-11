using McWod.Worlds.Admin;
using McWod.Worlds.Modrinth;

namespace McWod.Core.Tests.Worlds.Admin;

public sealed class DatapackNoteTests
{
    [Fact]
    public void SaysPendingVersionAndUpdate()
    {
        var p = new DatapackInfo { Name = "Terralith.zip", Enabled = true, Pending = true, ModrinthVersion = "2.5.7" };
        DatapackUpdate[] updates = [new() { Name = "Terralith.zip", Latest = "2.5.8", Available = true }];

        Assert.Equal("set at the next start, modrinth 2.5.7, update 2.5.8 available", DatapackNote.Describe(p, updates));
        Assert.Equal("active after the next start", DatapackNote.Describe(new DatapackInfo { Name = "a.zip", Enabled = true, New = true }, []));
        Assert.Equal(string.Empty, DatapackNote.Describe(new DatapackInfo { Name = "a.zip" }, []));
        Assert.Equal(string.Empty, DatapackNote.Describe(new DatapackInfo { Name = "a.zip", Enabled = false }, updates));
    }
}
