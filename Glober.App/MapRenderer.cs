using Glober.Shared;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Glober.App;

/// <summary>
/// Render data for one country.
/// Vertices: the corner points, each with a position and a color.
/// Indices: groups of 3 vertex numbers, each group forming one filled triangle.
/// OutlineIndices: pairs of vertex numbers, each pair forming one border line.
/// Triangles and outline share the same vertices.
/// </summary>
internal record CountryMesh(VertexPositionColor[] Vertices, int[] Indices, int[] OutlineIndices);

/// <summary>
/// Draws the world map: filled countries plus their borders.
/// Map coordinates are in degrees (x = longitude, y = minus latitude),
/// as produced by Glober.DataBuilder.
/// </summary>
internal class MapRenderer
{
    // One mesh per country, keyed by country Id (e.g. "dk")
    private readonly Dictionary<string, CountryMesh> _meshes = new();

    private readonly CountryMesh _ocean;

    // BasicEffect is MonoGame's built-in shader: it tells the graphics card
    // how to draw. Two instances are used: one for the filled countries
    // (per-vertex colors) and one for the borders (a single fixed color).
    // Both are created once and reused every frame.
    private readonly BasicEffect _effect;
    private readonly BasicEffect _outlineEffect;

    private Vector2 _center = Vector2.Zero;
    private float _zoom = 1f;

    public MapRenderer(GraphicsDevice graphicsDevice, Dictionary<string, CountryShape> shapes)
    {
        // The ocean: one rectangle covering the whole map (-180..180, -90..90),
        // drawn underneath the countries. Uses the same coordinates as the countries,
        // so it follows the camera when zooming and panning.
        Color oceanColor = Color.Navy;
        VertexPositionColor[] oceanVertices =
        [
            new(new Vector3(-180, -90, 0), oceanColor),
            new(new Vector3( 180, -90, 0), oceanColor),
            new(new Vector3( 180,  90, 0), oceanColor),
            new(new Vector3(-180,  90, 0), oceanColor)
        ];
        int[] oceanIndices = [0, 1, 2, 0, 2, 3];   // two triangles forming the rectangle
        _ocean = new CountryMesh(oceanVertices, oceanIndices, []);

        // Camera: maps the area x -180..180, y -90..90 (degrees) onto the viewport.
        // Arguments: left, right, bottom, top, near, far.
        // Bottom = 90 and top = -90 because y is stored as minus latitude.
        // Zooming and panning later means changing these bounds.
        Matrix projection = Matrix.CreateOrthographicOffCenter(-180, 180, 90, -90, 0, 1);

        _effect = new BasicEffect(graphicsDevice)
        {
            // Use the color stored in each vertex instead of one fixed color
            VertexColorEnabled = true,
        };

        _outlineEffect = new BasicEffect(graphicsDevice)
        {
            // Ignore the vertex colors and draw every line in DiffuseColor.
            // This lets the borders reuse the country vertices as-is.
            VertexColorEnabled = false,

            // Soft dark grey (RGB 0-1) rather than black: dense coastlines
            // (Arctic, Antarctica) would otherwise turn into solid black clusters.
            DiffuseColor = new Vector3(0.25f, 0.25f, 0.3f),
        };

        // Created once, outside the loop: creating a new Random per iteration
        // can produce identical sequences, and thereby identical colors.
        Random rng = new();

        foreach (CountryShape shape in shapes.Values)
        {
            // Vertices are stored flat (x, y, x, y, ...), so the number of
            // corners is half the number of floats.
            VertexPositionColor[] vertices = new VertexPositionColor[shape.Vertices.Length / 2];

            // One color per country, applied to all of its corners.
            // The 150-255 range keeps colors light, so neighbouring countries
            // stay distinguishable. Placeholder until a proper palette exists.
            Color color = new Color(rng.Next(150, 256), rng.Next(150, 256), rng.Next(150, 256));

            for (int i = 0; i < vertices.Length; i++)
            {
                // Corner i is stored at positions i*2 (x) and i*2+1 (y) in the flat array
                float x = shape.Vertices[i * 2];
                float y = shape.Vertices[i * 2 + 1];

                // z = 0: the map is flat
                vertices[i] = new VertexPositionColor(new Vector3(x, y, 0), color);
            }

            // Triangle indices need no conversion: they already refer to corner
            // numbers, and the corner order is unchanged. The outline is derived
            // from the triangles once here, not every frame.
            _meshes[shape.Id] = new CountryMesh(vertices, shape.Indices, FindOutline(shape.Indices));
        }
        UpdateCamera();
    }

    public void Draw(GraphicsDevice graphicsDevice)
    {
        
        // Draw both sides of every triangle. By default the graphics card skips
        // triangles whose corners run in one direction (back-face culling, an
        // optimisation for 3D); flipping y in the camera would otherwise hide every country.
        graphicsDevice.RasterizerState = RasterizerState.CullNone;


        // Draw the map three times side by side: shifted one world-width
        // left, not shifted, and one world-width right. Together with the
        // camera wrapping in Pan, this makes east-west panning seamless.
        foreach (float offset in new[] { -360f, 0f, 360f })
        {
            // World moves everything drawn with the effect; set before pass.Apply()
            Matrix world = Matrix.CreateTranslation(offset, 0, 0);
            _effect.World = world;
            _outlineEffect.World = world;

            // Pass 1: filled countries.
            // An effect can consist of several passes; BasicEffect has one.
            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();

                // Ocean first, so the countries are drawn on top of it
                graphicsDevice.DrawUserIndexedPrimitives(
                    PrimitiveType.TriangleList,
                    _ocean.Vertices, 0, _ocean.Vertices.Length,
                    _ocean.Indices, 0, _ocean.Indices.Length / 3);

                foreach (CountryMesh mesh in _meshes.Values)
                {
                    // Tiny countries can end up with no triangles; drawing zero triangles throws
                    if (mesh.Indices.Length == 0)
                        continue;

                    graphicsDevice.DrawUserIndexedPrimitives(
                        PrimitiveType.TriangleList,                     // every 3 indices form one triangle
                        mesh.Vertices, 0, mesh.Vertices.Length,
                        mesh.Indices, 0, mesh.Indices.Length / 3);      // number of triangles
                }
            }

            // Pass 2: borders, drawn after the countries so they appear on top.
            // GPU lines are always 1 pixel wide, regardless of zoom.
            foreach (EffectPass pass in _outlineEffect.CurrentTechnique.Passes)
            {
                pass.Apply();

                foreach (CountryMesh mesh in _meshes.Values)
                {
                    // Tiny countries can end up with no outline; drawing zero lines throws
                    if (mesh.OutlineIndices.Length == 0)
                        continue;

                    graphicsDevice.DrawUserIndexedPrimitives(
                        PrimitiveType.LineList,                         // every 2 indices form one line
                        mesh.Vertices, 0, mesh.Vertices.Length,
                        mesh.OutlineIndices, 0, mesh.OutlineIndices.Length / 2);  // number of lines
                }
            }
        }
    }
    public Vector2 ScreenToWorld(Point mousePosition, Rectangle mapArea)
    {
        float offsetX = mousePosition.X - mapArea.Center.X;
        float offsetY = mousePosition.Y - mapArea.Center.Y;
        float fractionX = offsetX / mapArea.Width;
        float fractionY = offsetY / mapArea.Height;
        float mapPointX = fractionX * (360f / _zoom) + _center.X;
        float mapPointY = fractionY * (180f / _zoom) + _center.Y;
        return new Vector2(mapPointX, mapPointY);
    }
    public void Pan(float dx, float dy)
    {
        _center.X += dx;
        _center.Y += dy;
        if (_center.X > 180) _center.X -= 360;
        if (_center.X < -180) _center.X += 360;
        _center.Y = Math.Clamp(_center.Y, -(90 - 90 / _zoom), 90 - 90 / _zoom);
        UpdateCamera();
    }
    public void Zoom(Point mousePosition, Rectangle mapArea, float factor)
    {
        Vector2 before = ScreenToWorld(mousePosition, mapArea);
        _zoom *= factor;
        _zoom = Math.Clamp(_zoom, 1, 300);
        Vector2 after = ScreenToWorld(mousePosition, mapArea);
        _center += before - after;
        Pan(0, 0);
    }
    private void UpdateCamera()
    {
        float halfWidth = 180 / _zoom;
        float halfHeight = 90 / _zoom;
        float left = _center.X - halfWidth;
        float right = _center.X + halfWidth;
        float top = _center.Y - halfHeight;
        float bottom = _center.Y + halfHeight;
        Matrix projection = Matrix.CreateOrthographicOffCenter(left, right, bottom, top, 0, 1);
        _effect.Projection = projection;
        _outlineEffect.Projection = projection;
    }
    public string? FindCountryAt(Vector2 mapPoint)
    {
        if (mapPoint.X > 180) _center.X -= 360;
        if (mapPoint.X < -180) _center.X += 360;
        foreach (var (id, mesh) in _meshes)
        {
            // Every 3 indices form one triangle with corners a, b, c
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                int ia = mesh.Indices[i];
                Vector2 a = new Vector2(mesh.Vertices[ia].Position.X, mesh.Vertices[ia].Position.Y);
                int ib = mesh.Indices[i + 1];
                Vector2 b = new Vector2(mesh.Vertices[ib].Position.X, mesh.Vertices[ib].Position.Y);
                int ic = mesh.Indices[i + 2];
                Vector2 c = new Vector2(mesh.Vertices[ic].Position.X, mesh.Vertices[ic].Position.Y);

                if (IsPointInTriangle(mapPoint, a, b, c)) return id;
            }
        }
        return null;
    }

    private static bool IsPointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float sideAB = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
        float sideBC = (c.X - b.X) * (p.Y - b.Y) - (c.Y - b.Y) * (p.X - b.X);
        float sideCA = (a.X - c.X) * (p.Y - c.Y) - (a.Y - c.Y) * (p.X - c.X);
        return (sideAB >= 0 && sideBC >= 0 && sideCA >= 0) || (sideAB <= 0 && sideBC <= 0 && sideCA <= 0);
    }

    // Finds the border edges of a triangle mesh.
    // An edge shared by two triangles lies inside the country; an edge used
    // by exactly one triangle lies on the border (outer coastline or the edge
    // of a hole). Returns the border edges as pairs of vertex numbers.
    private static int[] FindOutline(int[] indices)
    {
        // Key: an edge as a pair of vertex numbers. Value: number of triangles using it.
        Dictionary<(int, int), int> edgeCount = new();

        // Every 3 indices form one triangle with corners a, b, c
        for (int i = 0; i < indices.Length; i += 3)
        {
            int a = indices[i];
            int b = indices[i + 1];
            int c = indices[i + 2];

            // The triangle's three edges
            CountEdge(edgeCount, a, b);
            CountEdge(edgeCount, a, c);
            CountEdge(edgeCount, b, c);
        }

        // Keep only the edges used exactly once
        List<int> borderPoints = new();
        foreach (var ((a, b), count) in edgeCount)
        {
            if (count == 1)
            {
                borderPoints.Add(a);
                borderPoints.Add(b);
            }
        }
        return borderPoints.ToArray();
    }

    // Adds 1 to an edge's count. The smaller vertex number is always stored
    // first, so (2, 5) and (5, 2) are counted as the same edge.
    // GetValueOrDefault returns 0 for edges not seen before.
    private static void CountEdge(Dictionary<(int, int), int> edgeCount, int a, int b)
    {
        var key = (Math.Min(a, b), Math.Max(a, b));
        edgeCount[key] = edgeCount.GetValueOrDefault(key) + 1;
    }

    // Pans by a mouse movement in pixels. The number of degrees per pixel
    // depends on the zoom: at zoom 1, the whole 360 degrees span the map's width.
    public void PanByPixels(int dx, int dy, int viewportWidth)
    {
        float degreesPerPixel = 360f / _zoom / viewportWidth;
        // Minus: dragging the mouse right should move the map right,
        // which means the camera's center moves left
        Pan(-dx * degreesPerPixel, -dy * degreesPerPixel);
    }
}
