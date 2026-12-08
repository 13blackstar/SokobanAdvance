#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

public static class SlopeMeshGenerator
{
    [MenuItem("Tools/Generate Slope Meshes")]
    public static void Generate()
    {
        string folder = "Assets/Game/Model";
        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

        float dirtThickness = 0.5f;

        SaveSlopeMesh($"{folder}/PillarSlopeMesh.asset", "PillarSlopeMesh", dirtThickness, -5f, -5f);
        SaveSlopeMesh($"{folder}/FloatingSlopeMesh.asset", "FloatingSlopeMesh", dirtThickness, -0.35f, 0.65f);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Đã cập nhật PillarSlopeMesh và FloatingSlopeMesh với 3 khe Material (Cỏ - Đất - Đá)!");
    }

    private static void SaveSlopeMesh(string path, string meshName, float dirtThickness, float backBottomY, float frontBottomY)
    {
        Vector3 tBL = new Vector3(-0.5f, 0f, -0.5f);
        Vector3 tFL = new Vector3(-0.5f, 1f, 0.5f);
        Vector3 tFR = new Vector3(0.5f, 1f, 0.5f);
        Vector3 tBR = new Vector3(0.5f, 0f, -0.5f);

        Vector3 mBL = new Vector3(-0.5f, -dirtThickness, -0.5f);
        Vector3 mFL = new Vector3(-0.5f, 1f - dirtThickness, 0.5f);
        Vector3 mFR = new Vector3(0.5f, 1f - dirtThickness, 0.5f);
        Vector3 mBR = new Vector3(0.5f, -dirtThickness, -0.5f);

        Vector3 bBL = new Vector3(-0.5f, backBottomY, -0.5f);
        Vector3 bFL = new Vector3(-0.5f, frontBottomY, 0.5f);
        Vector3 bFR = new Vector3(0.5f, frontBottomY, 0.5f);
        Vector3 bBR = new Vector3(0.5f, backBottomY, -0.5f);

        Mesh mesh = new Mesh { name = meshName };
        mesh.vertices = new Vector3[]
        {
            tBL, tFL, tFR, tBR,

            tFL, tBL, mBL, mFL, // Trái (-X)
            tBR, tFR, mFR, mBR, // Phải (+X)
            tFR, tFL, mFL, mFR, // Trước (+Z)
            tBL, tBR, mBR, mBL, // Sau (-Z)

            mFL, mBL, bBL, bFL, // Trái (-X)
            mBR, mFR, bFR, bBR, // Phải (+X)
            mFR, mFL, bFL, bFR, // Trước (+Z)
            mBL, mBR, bBR, bBL, // Sau (-Z)
            bBL, bBR, bFR, bFL  // Đáy (-Y)
        };

        Vector2[] quadUV = new Vector2[]
        {
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0)
        };

        Vector2[] uvs = new Vector2[40];
        uvs[0] = new Vector2(0, 0); uvs[1] = new Vector2(0, 1); uvs[2] = new Vector2(1, 1); uvs[3] = new Vector2(1, 0);
        for (int i = 4; i < 40; i += 4)
        {
            uvs[i] = quadUV[0];
            uvs[i + 1] = quadUV[1];
            uvs[i + 2] = quadUV[2];
            uvs[i + 3] = quadUV[3];
        }
        mesh.uv = uvs;

        mesh.subMeshCount = 3;
        mesh.SetTriangles(new int[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.SetTriangles(new int[]
        {
            4, 5, 6, 4, 6, 7,
            8, 9, 10, 8, 10, 11,
            12, 13, 14, 12, 14, 15,
            16, 17, 18, 16, 18, 19
        }, 1);
        mesh.SetTriangles(new int[]
        {
            20, 21, 22, 20, 22, 23,
            24, 25, 26, 24, 26, 27,
            28, 29, 30, 28, 30, 31,
            32, 33, 34, 32, 34, 35,
            36, 37, 38, 36, 38, 39
        }, 2);

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, path);
    }
}
#endif