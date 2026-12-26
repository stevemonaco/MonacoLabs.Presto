namespace PrestoGallery.Showcase.Pages;

/// <summary>How a <see cref="CubeScene"/> draws its cube: seven numbers from 0 to 1, so going from one look to another is one tween.</summary>
/// <param name="Edge">The opacity of the edges.</param>
/// <param name="Hidden">The share of that the edges of the faces turned away keep.</param>
/// <param name="Fill">The opacity of the faces.</param>
/// <param name="Shade">How far the light darkens a face turned from it.</param>
/// <param name="Picture">How far each face's picture replaces its color and letter.</param>
/// <param name="Gloss">The strength of the sheen on the faces.</param>
/// <param name="Glow">The strength of the light the edges and the floor give off.</param>
public sealed record CubeLook(string Name, double Edge, double Hidden, double Fill, double Shade, double Picture, double Gloss, double Glow)
{
    public static readonly CubeLook Wireframe = new("Wireframe", 1, .4, 0, 0, 0, 0, 1);
    public static readonly CubeLook HiddenLine = new("Hidden line", 1, 0, 0, 0, 0, 0, .7);
    public static readonly CubeLook Solid = new("Solid", .7, 0, 1, .75, 0, .6, .3);
    public static readonly CubeLook Pictures = new("Pictures", .5, 0, 1, .5, 1, .35, .2);
    public static readonly CubeLook Glass = new("Glass", 1, .65, .3, .25, 0, 1, .85);

    public static readonly IReadOnlyList<CubeLook> All = [Wireframe, HiddenLine, Solid, Pictures, Glass];
}
