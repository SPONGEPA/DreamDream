using System;
using UnityEngine;

namespace shader
{
    [ExecuteInEditMode]
    [RequireComponent(typeof(Camera))]
    public class PostEffectsBase : MonoBehaviour
    {
        protected void CheckResources()
        {
            bool isSupported = CheckSupport();

            if (isSupported == false)
            {
                NotSupported();
            }
        }

        protected bool CheckSupport()
        {
            if (SystemInfo.supportsImageEffects == false || SystemInfo.supportsRenderTextures == false)
            {
                Debug.LogWarning("This platform doesnot support image effects or render textures.");
                return false;
            }

            return true;
        }

        protected void NotSupported()
        {
            enabled = false;
        }

        protected void Start()
        {
            CheckResources();
        }

        // Called when need to create the material used by this effect
        protected Material CheckshaderAndCreateMaterial(Shader shader, Material material)
        {
            if (shader == null)
            {
                return null;
            }

            if (shader.isSupported && material && material.shader == shader)
            {
                return material;
            }

            if (!shader.isSupported)
            {
                return null;
            }
            else
            {
                material = new Material(shader);
                material.hideFlags = HideFlags.DontSave;
                if (material)
                {
                    return material;
                }
                else
                {
                    return null;
                }
            }
        }
    }
}