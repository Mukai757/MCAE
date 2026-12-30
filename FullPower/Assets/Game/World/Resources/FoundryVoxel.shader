Shader "FullPower/FoundryVoxel"
{
    Properties
    {
        _MainTex ("Tiles", 2D) = "white" {}
        _Grid ("Survey grid", Range(0,1)) = 0
        _Clock ("Simulation seconds", Float) = 0
        _FogTint ("Section tint", Color) = (.119,.194,.253,1)
        _SectionZ ("Distance from section", Float) = 1000000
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
            #include "UnityCG.cginc"
            struct vertex
            {
                float4 pos : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 kind : TEXCOORD1;
            };
            struct vary
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 kind : TEXCOORD1;
                float3 world : TEXCOORD2;
            };
            sampler2D _MainTex;
            float _Grid;
            float _Clock;
            float _SectionZ;
            half4 _FogTint;
            vary vert (vertex v)
            {
                vary q;
                q.pos=UnityObjectToClipPos(v.pos);
                q.color=v.color;
                q.kind=v.kind;
                q.world=mul(unity_ObjectToWorld,v.pos).xyz;
                q.uv=v.uv;
                return q;
            }
            fixed4 frag (vary i) : SV_Target
            {
                half4 tile=tex2D(_MainTex,i.uv);
                clip(tile.a-.25);
                half3 tint=i.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    tint=GammaToLinearSpace(tint);
                #endif
                half3 col=tile.rgb*tint;
                if(i.kind.x>.5 && (i.kind.x<2.5 || i.kind.x>3.5))
                {
                    if(i.kind.x>1.5 && i.kind.x<2.5)
                    {
                        float2 p=floor(i.world.xz*12)/12.0;
                        float glint=sin(p.y*17.3+sin(p.x*2.6+_Clock*.61)*2.+_Clock*2.2)
                                   +cos(p.x*4.3-_Clock*1.3+sin(p.y*4.4));
                        col+=smoothstep(1.63,1.97,glint)*half3(.14,.23,.21);
                    }
                    float2 gridPos=i.kind.x>3.5?i.world.xy:i.world.xz;
                    float2 duv=abs(frac(gridPos-.5)-.5)/max(fwidth(gridPos),float2(.0001,.0001));
                    float edge=saturate(1.02-min(duv.x,duv.y));
                    col=lerp(col,col*.4+half3(.014,.056,.067),edge*_Grid);
                }
                else if(i.kind.x>2.5)
                {
                    col*=1.0+.16*sin(_Clock*3.+i.world.x*.5+i.world.z*.4);
                }
                float depth=i.world.z-_SectionZ;
                if(depth>1.001)
                {
                    half3 haze=_FogTint.rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        haze=GammaToLinearSpace(haze);
                    #endif
                    col=lerp(col,haze,min(.97,.28+depth*.052));
                }
                return fixed4(col,1);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
