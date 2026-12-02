namespace Godoodads.Tests.Flip;

using System.Linq;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using Godoodads.Flip.Core;
using static GdUnit4.Assertions;

// Brief godooflip §4.1: page sources, and the cache that makes and frees the faces that show.
[TestSuite]
public class PageSourceTests
{
    /// <summary>A source built in code, as a game with its own page data would write it.</summary>
    private sealed class JournalPages : IFlipBookPages
    {
        public int PageCount => 5;
        public int Made { get; private set; }

        public Control CreatePage(int page)
        {
            Made++;
            return new Label { Text = $"Day {page}" };
        }
    }

    private static ImageTexture Texture()
    {
        var image = Image.CreateEmpty(8, 8, false, Image.Format.Rgba8);
        return ImageTexture.CreateFromImage(image);
    }

    private static PackedScene Pack(Node root)
    {
        var scene = new PackedScene();
        scene.Pack(root);
        root.Free();
        return scene;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_page_list_makes_textures_and_scenes_into_pages()
    {
        var texture = Texture();
        var list = new FlipBookPageList();
        list.Pages.Add(texture);
        list.Pages.Add(Pack(new Label { Name = "Note", Text = "hello" }));
        list.Pages.Add(null);
        AssertThat(list.PageCount).IsEqual(3);

        var first = list.CreatePage(1);
        AssertThat(first).IsInstanceOf<TextureRect>();
        AssertThat(((TextureRect)first).Texture).IsSame(texture);
        var second = list.CreatePage(2);
        AssertThat(second).IsInstanceOf<Label>();
        AssertThat(((Label)second).Text).IsEqual("hello");
        AssertThat(list.CreatePage(3)).IsNull();
        AssertThat(list.CreatePage(0)).IsNull();
        AssertThat(list.CreatePage(4)).IsNull();
        first.Free();
        second.Free();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Every_face_of_every_spread_and_sheet_can_be_shown()
    {
        var source = new JournalPages();
        var cache = new PageCache();
        cache.Reset(source, new FlipBookStyle { FrontCoverOutside = Texture() });
        var spreads = new Spreads(source.PageCount);

        for (int s = 0; s < spreads.Count; s++)
        {
            foreach (var face in new[] { spreads.Left(s), spreads.Right(s) })
            {
                var control = cache.Get(face);
                bool expected = face.Kind is not (FaceKind.None or FaceKind.Blank);
                AssertThat(control != null).OverrideFailureMessage($"{face} on spread {s}").IsEqual(expected);
            }
        }
        for (int s = 0; s < spreads.ClosedBack; s++)
        {
            var (front, back) = spreads.Sheet(s);
            AssertThat(cache.Get(front)).OverrideFailureMessage($"sheet {s} front").IsNotNull();
            if (back.Kind != FaceKind.Blank)
                AssertThat(cache.Get(back)).OverrideFailureMessage($"sheet {s} back").IsNotNull();
        }

        AssertThat(cache.Get(Face.Content(3))).IsInstanceOf<Label>();
        AssertThat(((Label)cache.Get(Face.Content(3))).Text).IsEqual("Day 3");
        AssertThat(cache.Get(new Face(FaceKind.FrontCoverOutside))).IsInstanceOf<TextureRect>();
        AssertThat(cache.Get(new Face(FaceKind.BackCoverOutside))).IsInstanceOf<ColorRect>(); // no texture: cover colour
        AssertThat(PageCache.OnPaper(Face.Blank)).IsTrue();
        AssertThat(PageCache.OnPaper(new Face(FaceKind.FrontCoverInside))).IsFalse();
        cache.Clear();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Pages_are_made_once_while_they_show_and_freed_when_they_leave()
    {
        var source = new JournalPages();
        var cache = new PageCache();
        cache.Reset(source, null);
        var two = cache.Get(Face.Content(2));
        var three = cache.Get(Face.Content(3));
        AssertThat(cache.Get(Face.Content(2))).IsSame(two);
        AssertThat(source.Made).IsEqual(2);

        cache.Keep(new[] { Face.Content(3), Face.Content(4) });
        AssertThat(two.IsQueuedForDeletion()).IsTrue();
        AssertThat(three.IsQueuedForDeletion()).IsFalse();
        AssertThat(cache.Cached.ToArray()).ContainsExactly(Face.Content(3));

        cache.Reset(source, null);
        AssertThat(three.IsQueuedForDeletion()).IsTrue();
        AssertThat(cache.Cached.Count).IsEqual(0);
        var again = cache.Get(Face.Content(3));
        AssertThat(again).IsNotSame(three);
        cache.Clear();
    }
}
