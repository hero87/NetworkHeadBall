using UnityEngine;

namespace Striker
{
    // Each sheet contains a continuous leg and cleat. Flex the sock between two rigid
    // sections so the cleat can roll independently without a cut line at the ankle.
    sealed class LegSkin
    {
        readonly Transform hip;
        readonly Mesh skin;
        readonly Vector2 ankle;
        readonly Vector2[] studs;
        readonly Vector2[] rest;
        readonly Vector3[] posed;

        public LegSkin(Transform joint, bool side)
        {
            hip = joint;
            var art = hip.GetChild(0);
            var source = art.GetComponent<SpriteRenderer>();
            var sprite = source.sprite;
            Vector2 offset = art.localPosition;
            float scale = art.localScale.x/sprite.pixelsPerUnit;
            Vector2 Point(float x, float y) =>
                offset + (new Vector2(x,sprite.rect.height-y)-sprite.pivot)*scale;

            // Stud tips and ankle in slice pixels, in the same coordinates as the prefab.
            ankle = side ? Point(115,361) : Point(142,378);
            studs = side
                ? new[] { Point(50,562), Point(115,566), Point(240,591), Point(320,595), Point(380,574) }
                : new[] { Point(42,620), Point(108,659), Point(245,656), Point(278,602) };

            // Horizontal strips preserve the source UVs. Only the bend needs subdivision.
            const int rows = 16;
            rest = new Vector2[2*(rows+1)];
            posed = new Vector3[rest.Length];
            var uv = new Vector2[rest.Length];
            var indices = new int[rows*6];
            var rect = sprite.rect;
            var texture = sprite.texture;
            for (int i=0; i<=rows; i++)
            {
                int v = 2*i;
                float y = rect.height*i/rows;
                posed[v] = rest[v] = Point(0,y);
                posed[v+1] = rest[v+1] = Point(rect.width,y);
                uv[v] = new Vector2(rect.xMin/texture.width,(rect.yMax-y)/texture.height);
                uv[v+1] = new Vector2(rect.xMax/texture.width,uv[v].y);
                if (i == rows) break;
                int k = i*6;
                indices[k] = v;
                indices[k+1] = indices[k+3] = v+1;
                indices[k+2] = indices[k+5] = v+2;
                indices[k+4] = v+3;
            }
            skin = new Mesh { name = sprite.name };
            skin.MarkDynamic();
            skin.vertices = posed;
            skin.uv = uv;
            skin.triangles = indices;
            hip.gameObject.AddComponent<MeshFilter>().sharedMesh = skin;
            var renderer = hip.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.sortingOrder = source.sortingOrder;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_MainTex",texture);
            renderer.SetPropertyBlock(properties);
            source.enabled = false;
        }

        public void Dispose()
        {
            Object.Destroy(skin);
        }

        public void Bend(float torsoAngle, float legAngle, float shoeAngle, float reach, float lift, float free)
        {
            hip.localRotation = Quaternion.Euler(0,0,legAngle-torsoAngle);
            float a = legAngle*Mathf.Deg2Rad;
            float b = shoeAngle*Mathf.Deg2Rad;
            var up = new Vector2(Mathf.Sin(a),Mathf.Cos(a));
            var shoeUp = new Vector2(Mathf.Sin(b),Mathf.Cos(b));
            float depth = float.PositiveInfinity;
            foreach (var stud in studs)
                depth = Mathf.Min(depth,Vector2.Dot(stud-ankle,shoeUp));
            float floor = hip.parent.localPosition.y + hip.localPosition.x*Mathf.Sin(torsoAngle*Mathf.Deg2Rad)
                + Vector2.Dot(ankle,up) + depth;
            // Pin the stance foot. Free legs keep their natural arc above the ground.
            float adjust = Mathf.Max(-floor,(lift-floor)*(1-free));
            Vector2 shift = up*adjust + new Vector2(up.y,-up.x)*reach;
            float sin = Mathf.Sin(b-a), cos = Mathf.Cos(b-a);
            for (int i=0; i<rest.Length; i++)
            {
                Vector2 p = rest[i];
                Vector2 d = p-ankle;
                float weight = Mathf.SmoothStep(0,1,(.235f-d.y)/.24f);
                Vector2 boot = ankle + new Vector2(d.x*cos-d.y*sin,d.x*sin+d.y*cos) + shift;
                posed[i] = Vector2.LerpUnclamped(p,boot,weight);
            }
            skin.vertices = posed;
        }
    }
}
