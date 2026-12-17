using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;

// Builds a SpriteSkin mesh from one or more regions of a deferred UI texture.
internal static class WorkstationSkinnedSprite
{
    internal static Sprite Create(Texture2D texture, Rect uv, Vector2 size, string name,
        string[] boneNames, int[] parents, Vector2[] bonePositions, Func<Vector2,BoneWeight> weight,
        int columns, int rows)
    {
        var part = new WorkstationSpritePart { uv=uv, placement=new Rect(Vector2.zero,size) };
        return CreateLayers(texture,uv,size,name,boneNames,parents,bonePositions,new[]{part},
            (_,point)=>weight(point),columns,rows);
    }

    internal static Sprite CreateLayers(Texture2D texture, Rect uv, Vector2 size, string name,
        string[] boneNames, int[] parents, Vector2[] bonePositions, WorkstationSpritePart[] parts,
        Func<int,Vector2,BoneWeight> weight, int columns, int rows)
    {
        var region = new Rect(Mathf.Round(uv.x*texture.width),Mathf.Round(uv.y*texture.height),
            Mathf.Round(uv.width*texture.width),Mathf.Round(uv.height*texture.height));
        var sprite = Sprite.Create(texture,region,Vector2.zero,region.height/size.y,0,SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.DontSave;
        int verticesPerPart = (columns+1)*(rows+1);
        int count = verticesPerPart*parts.Length;
        var positions = new NativeArray<Vector3>(count,Allocator.Temp);
        var texcoords = new NativeArray<Vector2>(count,Allocator.Temp);
        var weights = new NativeArray<BoneWeight>(count,Allocator.Temp);
        var indices = new NativeArray<ushort>(parts.Length*columns*rows*6,Allocator.Temp);
        var bindPoses = new NativeArray<Matrix4x4>(boneNames.Length,Allocator.Temp);
        try
        {
            var spriteBones = new SpriteBone[boneNames.Length];
            for (int i=0; i<boneNames.Length; i++)
            {
                Vector2 position = Vector2.Scale(bonePositions[i],size);
                Vector2 local = parents[i]<0 ? position : position-Vector2.Scale(bonePositions[parents[i]],size);
                spriteBones[i] = new SpriteBone {
                    name=boneNames[i], parentId=parents[i], position=local, rotation=Quaternion.identity, length=80
                };
                bindPoses[i] = Matrix4x4.Translate(-(Vector3)position);
            }

            int index = 0;
            for (int partIndex=0; partIndex<parts.Length; partIndex++)
            {
                var part = parts[partIndex];
                int start = partIndex*verticesPerPart;
                for (int y=0; y<=rows; y++)
                for (int x=0; x<=columns; x++)
                {
                    int i = start+y*(columns+1)+x;
                    var fraction = new Vector2((float)x/columns,(float)y/rows);
                    var position = part.placement.min+Vector2.Scale(fraction,part.placement.size);
                    positions[i] = position;
                    texcoords[i] = part.uv.min+Vector2.Scale(fraction,part.uv.size);
                    weights[i] = weight(partIndex,new Vector2(position.x/size.x,position.y/size.y));
                }

                // Ordered parts overlap in the same Canvas draw call. Each part's
                // triangles stay on its own UV island.
                for (int y=0; y<rows; y++)
                for (int x=0; x<columns; x++)
                {
                    int a = start+y*(columns+1)+x, b = a+columns+1;
                    indices[index++] = (ushort)a;
                    indices[index++] = (ushort)b;
                    indices[index++] = (ushort)(a+1);
                    indices[index++] = (ushort)(a+1);
                    indices[index++] = (ushort)b;
                    indices[index++] = (ushort)(b+1);
                }
            }

            sprite.SetVertexCount(count);
            sprite.SetVertexAttribute(VertexAttribute.Position,positions);
            sprite.SetVertexAttribute(VertexAttribute.TexCoord0,texcoords);
            sprite.SetVertexAttribute(VertexAttribute.BlendWeight,weights);
            sprite.SetIndices(indices);
            sprite.SetBones(spriteBones);
            sprite.SetBindPoses(bindPoses);
        }
        finally
        {
            positions.Dispose();
            texcoords.Dispose();
            weights.Dispose();
            indices.Dispose();
            bindPoses.Dispose();
        }
        return sprite;
    }
}

[Serializable]
public sealed class WorkstationSpritePart
{
    public string name;
    public Rect uv;
    public Rect placement;
}
