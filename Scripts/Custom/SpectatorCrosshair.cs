using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Teal;
using Newtonsoft.Json;
using System.Linq;
using System.Reflection;
using RuntimeInspectorNamespace;
using UnityEngine.UI;
using Pointer = Teal.Pointer;


/*
 * Spectator crosshair overlay.
 * author: @Tomeno
 * script version: 0.1
 */

namespace ZoneX
{
    [DisallowMultipleComponent]
    public class SpectatorCrosshair : MonoBehaviour {
        private struct InterpState
        {
            public Vector3 playerPos;
            public Vector3 oldAimPos;
            public Vector3 newAimPos;
            public float lastUpdateTime;
            public float lastUpdateDelta;
            public Vector3 lastPumpDelta;
        }
        
        private InterpState interpState;
        private bool active;
        
        private float maxInterpTime = 0.1f;
        private void UpdatePlayer(Controls plr)
        {
            var curPos = plr.transform.position;
            if (!Net.IsServer)
            {
                ControlsPump controlsPump = plr.GetComponentInChildren<ControlsPump>();
                if (interpState.lastPumpDelta.x != controlsPump.targetAimDelta.x || interpState.lastPumpDelta.y != controlsPump.targetAimDelta.y)
                {
                    interpState.lastPumpDelta = controlsPump.targetAimDelta;
                    var curAim = curPos + interpState.lastPumpDelta;
                    var time = RealTime.timeSinceLevelLoad;
                    var aimUpdateDelta = time - interpState.lastUpdateTime;
                    
                    if (interpState.lastUpdateTime > 0)
                        interpState.lastUpdateDelta = Math.Min(aimUpdateDelta, maxInterpTime);
                    else
                        interpState.lastUpdateDelta = 0.02f;
                    interpState.lastUpdateTime = time;
                    interpState.oldAimPos = interpState.newAimPos;
                    interpState.newAimPos = curAim;
                }
                interpState.playerPos = curPos;
            }
            else
            {
                var curAim = plr.input.GetPointer(Pointer.AimWorld);
                if (curAim.x != interpState.oldAimPos.x || curAim.y != interpState.oldAimPos.y)
                {
                    var time = RealTime.timeSinceLevelLoad;
                    var aimUpdateDelta = time - interpState.lastUpdateTime;
                    if (interpState.lastUpdateTime > 0)
                        interpState.lastUpdateDelta = Math.Min(aimUpdateDelta, maxInterpTime);
                    else
                        interpState.lastUpdateDelta = 0.05f;
                    interpState.lastUpdateTime = time;
                    interpState.oldAimPos = interpState.newAimPos;
                    interpState.newAimPos = curAim;
                }
                interpState.playerPos = curPos;
            }
        }
        
        private Vector3 GetInterpAim()
        {
            var expectedInterval = Math.Max(Math.Min(interpState.lastUpdateDelta, maxInterpTime), 0.02f); // 50 TPS?
            var modifiedLerpTime = Math.Max(Math.Min(RealTime.timeSinceLevelLoad - interpState.lastUpdateTime, maxInterpTime), 0f);
            return Vector3.Lerp(interpState.oldAimPos, interpState.newAimPos, modifiedLerpTime / expectedInterval);
        }
        public Vector2 W2S(Vector3 inVec) {
            Vector2 outVec = GameCamera.Get.cam.WorldToScreenPoint(inVec);
            outVec.y = Screen.height - outVec.y;
            return outVec;
        }
        
        private void LateUpdate()
        {
            if (!Net.IsClient)
                return;
            
            try
            {
                Player local = Players.Get.GetLocalPlayer();
                if (!local)
                    return;
                
                GameCamera camera = GameCamera.Get;
                
                if (local.IsSpectator() && camera && camera.Target && !GameMenu.instance.IsVisible() && !camera.Target.player.IsDead())
                {
                    UpdatePlayer(camera.Target);
                    active = true;
                    GameCursor.instance.Disable(true);
                    GameCursor.instance.lineOn = false;
                    GameCursor.instance.crosshair.GetCrosshair.enabled = false;
                }
                else
                {
                    active = false;
                    GameCursor.instance.Disable(false);
                    GameCursor.instance.ChangeCursorToDefault();
                    GameCursor.instance.crosshair.GetCrosshair.enabled = true;
                }
            }
            catch (Exception ex)
            {
                Debug.Log("[SpectatorCrosshair:OnGUI] Caught exception " + ex.GetType());
            }
        }

        static Material lineMaterial;
        static void CreateLineMaterial()
        {
            if (!lineMaterial)
            {
                // Unity has a built-in shader that is useful for drawing simple colored things.
                Shader shader = Shader.Find("Hidden/Internal-Colored");
                lineMaterial = new Material(shader);
                lineMaterial.hideFlags = HideFlags.HideAndDontSave;
                // Turn on alpha blending
                lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                // Turn backface culling off
                lineMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                // Turn off depth writes
                lineMaterial.SetInt("_ZWrite", 0);
                lineMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
        }
         private void OnRenderObject()
         {
             try
             {
                 if (!active)
                     return;
                 
                 var cr = bl_UCrosshair.Instance.GetCrosshair;
                 CreateLineMaterial();
                 // Apply the line material
                 lineMaterial.SetPass(0);
                 
                 GL.PushMatrix();
                 // Set transformation matrix
                 GL.MultMatrix(transform.localToWorldMatrix);

                 var col = GameSettings.instance.CursorColor;
                 var interpAim = GetInterpAim();
                 
                 // Start lines draw call
                 GL.Begin(GL.LINES);
                 var lineCount = 24;
                 var radius = 0.5f;
                 GL.Color(col);
                 for (int i = 0; i < lineCount; ++i)
                 {
                     float a = (i + 0.5f) / (float)lineCount; // 0.5f to offset by half an interval and center the sections on the cardinals
                     float angle = a * Mathf.PI * 2;
                     // for a full circle, draw a whole line section here
                     GL.Vertex3(interpAim.x + Mathf.Cos(angle) * radius, interpAim.y + Mathf.Sin(angle) * radius, 0);
                 }
                 // effectively draws a dot
                 GL.Vertex3(interpAim.x - 0.025f, interpAim.y, 0);
                 GL.Vertex3(interpAim.x + 0.025f, interpAim.y, 0);
                 GL.Vertex3(interpAim.x, interpAim.y + 0.025f, 0);
                 GL.Vertex3(interpAim.x, interpAim.y - 0.025f, 0);
                 
                 var delta = interpAim - interpState.playerPos;
                    
                 var lineStart = interpState.playerPos + delta * (1.0f - GameCursor.instance.lineStartPercentage);
                 var lineEnd = interpState.playerPos + delta * GameCursor.instance.lineEndPercentage;

                 if (GameSettings.instance.SniperLine)
                 {
                     GL.Color(new Color(col.r, col.g, col.b, 0));
                     GL.Vertex3(lineStart.x, lineStart.y, 0);
                     GL.Color(new Color(col.r, col.g, col.b, 0.25f));
                     GL.Vertex3((lineStart.x + lineEnd.x) / 2f, (lineStart.y + lineEnd.y) / 2f, 0);
                     GL.Vertex3((lineStart.x + lineEnd.x) / 2f, (lineStart.y + lineEnd.y) / 2f, 0);
                     GL.Color(col);
                     GL.Vertex3(lineEnd.x, lineEnd.y, 0);
                 }
                 
                 // End draw call
                 GL.End();
                 GL.PopMatrix();
             }
             catch (Exception ex)
             {
                 Debug.Log("[SpectatorCrosshair:OnRenderObject] Caught exception " + ex.GetType());
             }
         }
    }
}
