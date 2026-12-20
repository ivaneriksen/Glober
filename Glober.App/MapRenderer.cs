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
            Projection = projection
        };

        _outlineEffect = new BasicEffect(graphicsDevice)
        {
            // Ignore the vertex colors and draw every line in DiffuseColor.
            // This lets the borders reuse the country vertices as-is.
            VertexColorEnabled = false,

            // Soft dark grey (RGB 0-1) rather than black: dense coastlines
            // (Arctic, Antarctica) would otherwise turn into solid black clusters.
            DiffuseColor = new Vector3(0.25f, 0.25f, 0.3f),
            Projection = projection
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
    }

    public void Draw(GraphicsDevice graphicsDevice)
    {
        
        // Draw both sides of every triangle. By default the graphics card skips
        // triangles whose corners run in one direction (back-face culling, an
        // optimisation for 3D); flipping y in the camera would otherwise hide every country.
        graphicsDevice.RasterizerState = RasterizerState.CullNone;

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
}
