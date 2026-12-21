using UnityEngine;

namespace Battleship.Visuals
{
    /// <summary>
    /// Creates guaranteed non-pink materials using bundled Resources shaders
    /// (BattleshipSimpleLit / SimpleUnlit / SimpleTransparent) with safe fallbacks.
    /// Works reliably in Unity 6 Editor and standalone Windows builds.
    /// </summary>
    public static class MaterialFactory
    {
        private static Shader _litShader;
        private static Shader _unlitShader;
        private static Shader _transparentShader;
        private static Material _primitiveFallbackMat;

        private static void EnsureShaders()
        {
            if (_litShader == null)
            {
                _litShader = Resources.Load<Shader>("BattleshipSimpleLit");
                if (_litShader == null) _litShader = Shader.Find("Battleship/SimpleLit");
                if (_litShader == null) _litShader = Shader.Find("Standard");
                if (_litShader == null) _litShader = Shader.Find("Legacy Shaders/Diffuse");
            }

            if (_unlitShader == null)
            {
                _unlitShader = Resources.Load<Shader>("BattleshipSimpleUnlit");
                if (_unlitShader == null) _unlitShader = Shader.Find("Battleship/SimpleUnlit");
                if (_unlitShader == null) _unlitShader = Shader.Find("Unlit/Color");
                if (_unlitShader == null) _unlitShader = _litShader;
            }

            if (_transparentShader == null)
            {
                _transparentShader = Resources.Load<Shader>("BattleshipSimpleTransparent");
                if (_transparentShader == null) _transparentShader = Shader.Find("Battleship/SimpleTransparent");
                if (_transparentShader == null) _transparentShader = _unlitShader;
            }
        }

        private static Material CreateFallback(Color color)
        {
            if (_primitiveFallbackMat == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var mr = tmp.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                    _primitiveFallbackMat = new Material(mr.sharedMaterial);
                Object.DestroyImmediate(tmp);
            }

            if (_primitiveFallbackMat != null)
            {
                var mat = new Material(_primitiveFallbackMat);
                mat.color = color;
                return mat;
            }
            return new Material(Shader.Find("Sprites/Default")) { color = color };
        }

        public static Material CreateLit(Color color, float ambient = 0.38f)
        {
            EnsureShaders();
            if (_litShader == null) return CreateFallback(color);

            var mat = new Material(_litShader);
            mat.color = color;
            if (mat.HasProperty("_Ambient"))
                mat.SetFloat("_Ambient", ambient);
            return mat;
        }

        public static Material CreateUnlit(Color color)
        {
            EnsureShaders();
            if (_unlitShader == null) return CreateFallback(color);

            var mat = new Material(_unlitShader);
            mat.color = color;
            return mat;
        }

        public static Material CreateTransparent(Color color)
        {
            EnsureShaders();
            if (_transparentShader == null) return CreateFallback(color);

            var mat = new Material(_transparentShader);
            mat.color = color;
            return mat;
        }
    }
}
