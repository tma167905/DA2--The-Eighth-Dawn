Shader "TED/GrassPrototype/MeadowLit"
{
 Properties { _WindStrength("Wind Strength", Range(0,0.25))=0.12 _WindSpeed("Wind Speed", Float)=1.7 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _WindStrength, _WindSpeed;
 CBUFFER_END
 float _TedNight;   // toàn cục: 0 ngày, 1 đêm (DayNightLighting đặt)
 struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; };
 struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; };
 Varyings vert(Attributes v) {
 Varyings o;
 float3 p=TransformObjectToWorld(v.positionOS.xyz);
 float phase=dot(p.xz,float2(.77,.38))+_Time.y*_WindSpeed;
 float w=v.color.a*v.color.a*_WindStrength;
 p.x+=w*(sin(phase)+.35*sin(phase*2.1)); p.z+=w*.5*cos(phase*.87);
 o.positionCS=TransformWorldToHClip(p); o.positionWS=p;
 o.normalWS=TransformObjectToWorldNormal(v.normalOS);
 o.color=v.color; o.fog=ComputeFogFactor(o.positionCS.z); return o;
 }
 half4 frag(Varyings i):SV_Target {
 Light l=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
 half ndl=saturate(dot(normalize(i.normalWS),l.direction));
 half3 shade=half3(.56,.62,.48)+l.color*(.17+.18*ndl)*lerp(.48,1,l.shadowAttenuation);
 float2 p=i.positionWS.xz;
 float wave=sin(.83*p.x+.49*p.y+sin(p.y*1.17))*.44+sin(.62*p.y-.55*p.x)*.32+sin(2.3*p.x+.77*p.y)*.12;
 float sun=smoothstep(-.7,.58,wave);
 float grass=smoothstep(.01,.09,i.color.g-i.color.r);
 float ground=1-smoothstep(0,.12,i.color.a);
 float3 tint=lerp(float3(.70,.90,.86),float3(1.10,1.06,.82),sun);
 float3 base=SRGBToLinear(saturate(i.color.rgb));
 float3 col=base*shade*lerp(float3(1,1,1),tint*lerp(.70,1.17,sqrt(i.color.a)),grass);
 col*=lerp(float3(.35,.59,.78),float3(1,1,1),l.shadowAttenuation);
 float petal=smoothstep(.32,.68,i.color.b);
 col*=lerp(1,1.18+.05*wave,petal);
 float edge=smoothstep(.025,.11,i.color.r-i.color.g)*(1-smoothstep(.1,.3,i.color.a));
 float grit=sin(p.x*32.+sin(p.y*42.))*sin(p.y*28.)*.025;
 col*=1+edge*(grit+.08*wave-.09);
 col*=lerp(float3(.82,.90,.92),float3(1,1,1),smoothstep(-.95,-.25,wave));
 col*=lerp(float3(1,1,1),float3(.22,.33,.66),_TedNight);   // cỏ tối và ngả xanh cùng mô hình khi về đêm
 return half4(MixFog(col,i.fog),1);
 }
 ENDHLSL
 }
 }
 Fallback Off
}