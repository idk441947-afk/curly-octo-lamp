// Opaque faceted rock, crystal and character shader. Both rendering paths use
// exactly the same lighting. Batched vertices store self-illumination in alpha.
Shader "Mines/Basalt"
{
    Properties
    {
        _Swatch ("Color and light", Color) = (1,1,1,0)
        _PerVertex ("Use vertex colors", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Swatch;
            half _PerVertex;
            float4 _MinesEye;
            float4 _MinesBeam;
            struct Vertex {
                float4 vertex : POSITION;
                half3 normal : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Fragment {
                float4 pos : SV_POSITION;
                half3 rgb : COLOR0;
                float3 offset : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Fragment vert(Vertex v)
            {
                Fragment o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Fragment, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                half4 c = lerp(_Swatch, v.color, _PerVertex);
                half3 n = UnityObjectToWorldNormal(v.normal);
                float3 offset = mul(unity_ObjectToWorld, v.vertex).xyz - _MinesEye.xyz;
                half key = saturate(dot(n,half3(-.39,.83,-.39)));
                half edge = pow(1.0h - saturate(dot(n,normalize(-offset))), 3.0h);
                half3 lighting = half3(.51,.54,.63) + key * half3(.48,.415,.3) + .10h * edge;
                o.rgb = c.rgb * lerp(lighting, 1.0h, saturate(c.a));
                o.offset = offset;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Fragment i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float d2 = max(.001, dot(i.offset,i.offset));
                half beam = smoothstep(.875, .965, dot(i.offset,_MinesBeam.xyz)*rsqrt(d2));
                half lamp = _MinesBeam.w * (1.9h*beam + .16h) / (1.0h + .032h*d2);
                half4 c = half4(i.rgb + (i.rgb + .023h)*lamp*half3(1,.85,.6),1);
                UNITY_APPLY_FOG(i.fogCoord,c);
                // Night vision operates after fog, leaving a readable silhouette.
                half l = dot(c.rgb,half3(.28,.63,.09));
                half3 green = half3(.23,1.12,.85)*sqrt(max(.012h,l)) + .31h*c.rgb;
                c.rgb = lerp(c.rgb,green,_MinesEye.w);
                return c;
            }
            ENDCG
        }
    }
}
