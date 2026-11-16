using System.Text.Json;
using CheckLore.Core.Models;
using CheckLore.Tests.Infrastructure;
using FluentAssertions;

namespace CheckLore.Tests;

public class BoardJsonSmokeTests
{
    [Fact]
    public void Board_roundtrip_preserves_items_links_statuses_and_ids()
    {
        var board = new Board
        {
            Name = "Smoke",
            Items =
            [
                new CardItem { Id = "card-1", Type = "note", Title = "One", X = 10, Y = 20, W = 240, H = 160 },
                new CardItem { Id = "card-2", Type = "tome", Title = "Two", X = 30, Y = 40, W = 200, H = 120 }
            ],
            Links =
            [
                new CardLink { Id = "link-1", From = "card-1", To = "card-2" }
            ],
            Statuses =
            [
                new StatusDefinition { Id = "todo", Label = "To do", Title = "To do", Color = "#6b7280" },
                new StatusDefinition { Id = "done", Label = "Done", Title = "Done", Color = "#22c55e" }
            ]
        };

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        var json = JsonSerializer.Serialize(board, options);
        var restored = JsonSerializer.Deserialize<Board>(json, options);

        restored.Should().NotBeNull();
        restored!.Items.Should().HaveCount(board.Items.Count);
        restored.Links.Should().HaveCount(board.Links.Count);
        restored.Statuses.Should().HaveCount(board.Statuses.Count);

        restored.Items.Select(i => i.Id).Should().Equal(board.Items.Select(i => i.Id));
        restored.Links.Select(l => l.Id).Should().Equal(board.Links.Select(l => l.Id));
        restored.Links.Select(l => (l.From, l.To)).Should().Equal(board.Links.Select(l => (l.From, l.To)));
        restored.Statuses.Select(s => s.Id).Should().Equal(board.Statuses.Select(s => s.Id));
    }

    [Fact]
    public void Board_Normalize_repairs_broken_data_without_throwing()
    {
        var board = new Board
        {
            Items = null!,
            Links = null!,
            Statuses = null!,
            Width = -10,
            Height = double.NaN
        };

        board.Items = null!;
        board.Items = new List<CardItem>
        {
            new() { Id = "bad", Type = "note", X = double.NaN, Y = double.PositiveInfinity, W = -5, H = 0 }
        };

        var act = () => board.Normalize();

        act.Should().NotThrow();
        board.Items.Should().NotBeNull();
        board.Links.Should().NotBeNull();
        board.Statuses.Should().NotBeNull();
        board.Width.Should().BeGreaterThan(0);
        board.Height.Should().BeGreaterThan(0);

        var item = board.Items.Should().ContainSingle().Subject;
        item.X.Should().Be(0);
        item.Y.Should().Be(0);
        item.W.Should().BeGreaterThan(0);
        item.H.Should().BeGreaterThan(0);
    }
}
