using System.IO;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireDepartment.Game
{
    /// <summary>Reads the meshes and pictures of our models. The files have the form of OBJ and the name .txt: the game leaves out .obj files when it publishes a mod.</summary>
    internal static class ModelFiles
    {
        internal static Mesh ReadMesh(string folder, string file) =>
            ToMesh(ObjReader.Read(File.ReadAllText(Path.Combine(folder, file))), Path.GetFileNameWithoutExtension(file));

        /// <summary>One vertex for each corner, with the normals and texture coordinates of the file. The mesh stays readable.</summary>
        internal static Mesh ToMesh(ObjMesh obj, string name)
        {
            var vertices = new Vector3[obj.Positions.Length / 3];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vector3(obj.Positions[3 * i], obj.Positions[3 * i + 1], obj.Positions[3 * i + 2]);
                normals[i] = new Vector3(obj.Normals[3 * i], obj.Normals[3 * i + 1], obj.Normals[3 * i + 2]);
                uv[i] = new Vector2(obj.TexCoords[2 * i], obj.TexCoords[2 * i + 1]);
            }

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = obj.Triangles;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        internal static Texture2D Picture(string file, bool linear)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(file))) throw new InvalidDataException("Not a picture: " + file);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            texture.Compress(true);     // a quarter of the graphics memory
            texture.Apply(false, true); // no second copy in the main memory
            return texture;
        }
    }
}
