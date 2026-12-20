using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;
using Glober.Shared;
using System;
using Microsoft.Xna.Framework;

namespace Glober.App;

internal record CountryMesh(VertexPositionColor[] Vertices, int[] Indices, int[] OutlineIndices);
internal class MapRenderer
{
    private readonly Dictionary<string, CountryMesh> _meshes = new();
    private readonly BasicEffect _effect;
    private readonly BasicEffect _outlineEffect;

    public MapRenderer(GraphicsDevice graphicsDevice, Dictionary<string, CountryShape> shapes)
    {
        _effect = new BasicEffect(graphicsDevice)
        {
            // Use the color stored in each vertex (instead of one fixed color)
            VertexColorEnabled = true,

            // Camera: maps the area x -180..180, y -90..90 (degrees) to the window.
            // Arguments: left, right, bottom, top, near, far.
            // Bottom = 90 and top = -90 because y was stored as minus latitude.
            Projection = Matrix.CreateOrthographicOffCenter(-180, 180, 90, -90, 0, 1)
        };

        _outlineEffect = new BasicEffect(graphicsDevice)
        {
            VertexColorEnabled = false,
            DiffuseColor = new Vector3(0.25f, 0.25f, 0.3f),
            Projection = Matrix.CreateOrthographicOffCenter(-180, 180, 90, -90, 0, 1)
        };

        // Converts the loaded shapes into meshes the graphics card can draw.
        // Created once, outside the loop: a new Random per iteration
        // could produce identical colors for countries created in quick succession.
        Random rng = new();

        foreach (CountryShape shape in shapes.Values)
        {
            // Vertices are stored flat (x, y, x, y, ...), so the number of
            // corners is half the number of floats.
            VertexPositionColor[] vertices = new VertexPositionColor[shape.Vertices.Length / 2];

            // One color per country, applied to all of its corners.
            // The 150-255 range keeps colors light, so borders between
            // neighbouring countries remain visible. Placeholder until a proper palette exists.
            Color color = new Color(rng.Next(150, 256), rng.Next(150, 256), rng.Next(150, 256));

            for (int i = 0; i < vertices.Length; i++)
            {
                // Corner i is stored at positions i*2 (x) and i*2+1 (y) in the flat array
                float x = shape.Vertices[i * 2];
                float y = shape.Vertices[i * 2 + 1];

                // z = 0: the map is flat
                vertices[i] = new VertexPositionColor(new Vector3(x, y, 0), color);
            }

            // Indices need no conversion: they already refer to corner numbers,
            // and the corner order is unchanged.
            _meshes[shape.Id] = new CountryMesh(vertices, shape.Indices, FindOutline(shape.Indices));
        }
    }
    private static int[] FindOutline(int[] indices)
    {
        Dictionary<(int, int), int> edgeCount = new();
        for (int i = 0; i < indices.Length; i += 3)
        {
            int a = indices[i];
            int b = indices[i + 1];
            int c = indices[i + 2];

            CountEdge(edgeCount, a, b);
            CountEdge(edgeCount, a, c);
            CountEdge(edgeCount, b, c);
        }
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
    private static void CountEdge(Dictionary<(int, int), int> edgeCount, int a, int b)
    {
        var key = (Math.Min(a, b), Math.Max(a, b));
        edgeCount[key] = edgeCount.GetValueOrDefault(key) + 1;
    }
    // BasicEffect is MonoGame's built-in shader: it tells the graphics card
    // how to draw the triangles. Created once and reused every frame.
    

    

    public void Draw(GraphicsDevice graphicsDevice)
    {
        // Draw both sides of every triangle. By default the graphics card skips
        // triangles whose corners run in one direction (an optimisation for 3D),
        // and flipping y in the camera can make every country invisible.
        graphicsDevice.RasterizerState = RasterizerState.CullNone;

        // A shader can consist of several passes; BasicEffect has one.
        foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();

            foreach (CountryMesh mesh in _meshes.Values)
            {
                // Tiny countries can end up with no triangles; drawing zero triangles throws
                if (mesh.Indices.Length == 0)
                    continue;

                graphicsDevice.DrawUserIndexedPrimitives(
                    PrimitiveType.TriangleList,   // every 3 indices form one triangle
                    mesh.Vertices, 0, mesh.Vertices.Length,
                    mesh.Indices, 0, mesh.Indices.Length / 3);  // number of triangles
            }
        }
        foreach (EffectPass pass in _outlineEffect.CurrentTechnique.Passes)
        {
            pass.Apply();

            foreach (CountryMesh mesh in _meshes.Values)
            {
                // Some tiny countries have no outline; drawing zero lines throws
                if (mesh.OutlineIndices.Length == 0)
                    continue;

                graphicsDevice.DrawUserIndexedPrimitives(
                    PrimitiveType.LineList,       // every 2 indices form one line
                    mesh.Vertices, 0, mesh.Vertices.Length,
                    mesh.OutlineIndices, 0, mesh.OutlineIndices.Length / 2);  // number of lines
            }
        }
    }
}
