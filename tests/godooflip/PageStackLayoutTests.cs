namespace Godoodads.Tests.Flip;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using static GdUnit4.Assertions;

// Brief godooflip §4.1 Thickness: each half's page sits on its stack, with the stack's edges below it.
[TestSuite]
[RequireGodotRuntime]
public class PageStackLayoutTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    private static FlipBook MakeBook(float sheet, int pages = 6)
    {
        var book = AutoFree(new FlipBook
        {
            Size = new Vector2(800, 560),
            Style = new FlipBookStyle { TurnDuration = 0.05f, SheetThickness = sheet },
        });
        for (int i = 1; i <= pages; i++)
            book.AddChild(new Label { Text = $"Page {i}" });
        Tree.Root.AddChild(book);
        return book;
    }

    private static T Internal<T>(FlipBook book, string name) where T : Node =>
        book.GetChildren(includeInternal: true).OfType<T>().Single(n => n.Name == name);

    private static void AssertHalf(FlipBook book, string page, string edge, float top, float stack, string when)
    {
        var rect = Internal<TextureRect>(book, page);
        var band = Internal<StackEdge>(book, edge);
        AssertThat(rect.Position.Y).OverrideFailureMessage($"{page} top {when}").IsEqualApprox(top, 0.01f);
        AssertThat(rect.Size.Y).OverrideFailureMessage($"{page} height {when}").IsEqualApprox(560f - 6f, 0.01f);
        AssertThat(band.Visible).OverrideFailureMessage($"{edge} shown {when}").IsEqual(stack > 0);
        if (stack > 0)
        {
            AssertThat(band.Position.Y).OverrideFailureMessage($"{edge} top {when}").IsEqualApprox(top + 554f, 0.01f);
            AssertThat(band.Size.Y).OverrideFailureMessage($"{edge} height {when}").IsEqualApprox(stack, 0.01f);
        }
    }

    [TestCase]
    public async Task Pages_sit_on_their_stacks_at_rest_and_during_a_turn()
    {
        var book = MakeBook(2f); // 3 sheets: 6 px reserved at the top
        AssertHalf(book, "LeftPage", "LeftStackEdge", 6f, 0f, "on spread 1");
        AssertHalf(book, "RightPage", "RightStackEdge", 0f, 6f, "on spread 1");

        book.Next(); // the first sheet lifts off the right stack
        AssertHalf(book, "RightPage", "RightStackEdge", 2f, 4f, "mid-turn");
        ulong end = Time.GetTicksMsec() + 3000;
        while (book.IsTurning && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).IsFalse();
        AssertHalf(book, "LeftPage", "LeftStackEdge", 4f, 2f, "on spread 2");
        AssertHalf(book, "RightPage", "RightStackEdge", 2f, 4f, "on spread 2");
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task Pages_stay_on_whole_pixels_with_a_fractional_sheet_thickness()
    {
        var book = MakeBook(0.6f, pages: 7); // 4 sheets: 2.4 px, 1.2 px, ... unsnapped
        for (int spread = 1; spread <= book.Spreads.LastOpen; spread++)
        {
            book.GoToSpread(spread, animated: false);
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            foreach (var name in new[] { "LeftPage", "RightPage" })
            {
                var rect = Internal<TextureRect>(book, name);
                AssertThat(rect.Position.Y).OverrideFailureMessage($"{name} top on spread {spread}").IsEqual(Mathf.Round(rect.Position.Y));
                AssertThat(rect.Size.Y).OverrideFailureMessage($"{name} height on spread {spread}").IsEqual(Mathf.Round(rect.Size.Y));
            }
        }
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public void A_flat_book_keeps_the_whole_rect()
    {
        var book = MakeBook(0f);
        var right = Internal<TextureRect>(book, "RightPage");
        AssertThat(right.Position).IsEqual(new Vector2(400, 0));
        AssertThat(right.Size).IsEqual(new Vector2(400, 560));
        AssertThat(Internal<StackEdge>(book, "RightStackEdge").Visible).IsFalse();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public void A_closed_book_stands_on_all_its_sheets()
    {
        var book = AutoFree(new FlipBook
        {
            Size = new Vector2(800, 560),
            StartSpread = 0,
            Style = new FlipBookStyle { SheetThickness = 2f },
        });
        for (int i = 1; i <= 6; i++)
            book.AddChild(new Label());
        Tree.Root.AddChild(book);
        AssertHalf(book, "RightPage", "RightStackEdge", 0f, 6f, "closed front");
        AssertThat(Internal<StackEdge>(book, "LeftStackEdge").Visible).IsFalse();
        Tree.Root.RemoveChild(book);
    }
}
