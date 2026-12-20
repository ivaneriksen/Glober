using Glober.Shared;
using LibTessDotNet;
using Microsoft.VisualBasic;
using System.Numerics;
using System.Text.Json;

namespace Glober.DataBuilder;

internal static class MapBuilder
{
    // Combines all of a country's shapes into ONE set of triangles,
    // so the game can draw the whole country in one go.
    public static CountryShape BuildShape(string id, List<GeoFeature> features)
    {
        // The big lists that collect everything.
        // vertices is flat: x, y, x, y, ... (two numbers per corner)
        List<float> vertices = new();
        List<int> indices = new();

        // A country can have several features (e.g. the UK's four parts)
        foreach (GeoFeature f in features)
        {
            // Each feature can have several polygons (e.g. Denmark's islands)
            List<List<List<Vector2>>> polygons = ParseGeometry(f.Geometry);

            foreach (List<List<Vector2>> p in polygons)
            {
                // Cut this one polygon into triangles.
                // Its indices start at 0, as if it were alone.
                var (polyVertices, polyIndices) = Triangulate(p);

                // How many corners are ALREADY in the big list?
                // That's where this polygon's corners will start.
                // Divided by 2, because every corner takes two numbers (x and y).
                int offset = vertices.Count / 2;

                // Add this polygon's corners to the end of the big list
                foreach (Vector2 v in polyVertices)
                {
                    vertices.Add(v.X);
                    vertices.Add(v.Y);
                }

                // Add its triangles, shifted by the offset,
                // so they point at THIS polygon's corners, not the first polygon's
                foreach (int i in polyIndices)
                {
                    indices.Add(i + offset);
                }
            }
        }

        // The size is fixed now, so turn the lists into arrays
        return new CountryShape
        {
            Id = id,
            Vertices = vertices.ToArray(),
            Indices = indices.ToArray()
        };
    }
    public static (List<Vector2> vertices, List<int> indices) Triangulate(List<List<Vector2>> polygon)
    {
        // Create the tessellator that turns polygon's outline into triangles
        Tess tess = new Tess();
        // Add each ring (outer border and any holes) as a contour
        foreach (List<Vector2> ring in polygon)
        {
            ContourVertex[] contourVertices = new ContourVertex[ring.Count];
            for (int i = 0; i < ring.Count; i++)
            {
                contourVertices[i].Position = new Vec3(ring[i].X, ring[i].Y, 0);
            }
            tess.AddContour(contourVertices);
        }
        // Fill the outline with triangles; EvenOdd leaves holes empty
        tess.Tessellate(WindingRule.EvenOdd, ElementType.Polygons, 3);
        // Convert the result back: corners as Vector2, Triangles as groups of 3 indices
        List<Vector2> vertices = new();
        foreach (ContourVertex v in tess.Vertices)
        {
            Vector2 vector = new Vector2(v.Position.X, v.Position.Y);
            vertices.Add(vector);
        }
        return (vertices, tess.Elements.ToList());
    }
    public static List<List<List<Vector2>>> ParseGeometry(GeoGeometry geometry)
    {
        List<List<List<Vector2>>> polygons = new();
        string type = geometry.Type;
        if (type == "Polygon")
        {
            List<List<Vector2>> rings = ParsePolygon(geometry.Coordinates);
            polygons.Add(rings);
            return polygons;
        }
        else if (type == "MultiPolygon")
        {
            foreach (JsonElement polygon in geometry.Coordinates.EnumerateArray())
            {
                polygons.Add(ParsePolygon(polygon));
            }
            return polygons;
        }
        throw new InvalidDataException($"Unknown geometry type: {type}");
    }
    public static List<List<Vector2>> ParsePolygon(JsonElement polygon)
    {
        List<List<Vector2>> rings = new();
        foreach (JsonElement ring in polygon.EnumerateArray())
        {
            rings.Add(ParseRing(ring));
        }
        return rings;
    }
    public static List<Vector2> ParseRing(JsonElement ring)
    {
        List<Vector2> points = new();
        foreach (JsonElement point in ring.EnumerateArray())
        {
            double lon = point[0].GetDouble();
            double lat = point[1].GetDouble();
            points.Add(Project(lon, lat));
        }
        return points;
    }
    public static Vector2 Project(double lon, double lat)
    {
        return new Vector2((float)lon, (float)-lat);
    }
}
