using CheckLore.Core.Services;
using CheckLore.Tests.Infrastructure;
using FluentAssertions;

namespace CheckLore.Tests;

public class TomeServiceSmokeTests
{
    [Fact]
    public void TomeService_write_and_read_preserves_tomeType_and_content()
    {
        using var temp = new TempWorkspace();
        var tomes = new TomeService(temp.Workspace);
        var path = temp.Workspace.TomePath("smoke-tome");

        Directory.CreateDirectory(temp.Workspace.TomesDir);
        File.WriteAllText(path, "{}");

        var written = tomes.Write(path, "Smoke title", "Hello **world**", "markdown");
        var read = tomes.Read(path);

        written.Should().BeTrue();
        read.Should().NotBeNull();
        read!.Title.Should().Be("Smoke title");
        read.Content.Should().Be("Hello **world**");
        read.TomeType.Should().Be("markdown");
    }
}
