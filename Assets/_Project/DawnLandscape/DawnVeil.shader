Shader "TED/DawnVeil" {
// Màn sương quanh mép bản đồ. _TedNight (toàn cục, DayNightLighting đặt) đổi sương trắng ban ngày thành sương xanh thẫm ban đêm.
SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
Pass { Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float _TedNight;
struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float4 c:COLOR;};
V vert(float3 p:POSITION,float4 c:COLOR){V o;o.p=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.p);o.c=c;return o;}
half4 frag(V i):SV_Target{
float2 p=i.p.xz*.45+i.p.y*float2(.9,-.7);float t=_Time.y*.14;   // có độ cao nên không còn sọc dọc
float v=.5+.23*sin(.47*p.x+.32*p.y+t+sin(p.y*.55))+.17*sin(p.y*1.1-p.x*.49-t)+.08*sin(1.7*p.x+1.3*p.y+t);
float h=1-smoothstep(.2,3.2+2.6*v,i.p.y);
float d=smoothstep(1.,6.,distance(i.p,_WorldSpaceCameraPos));
float a=i.c.a*lerp(.72,1.05,v)*lerp(h*h*.85,1.,i.c.r)*d;
float3 day=lerp(float3(.55,.74,.76),float3(.90,.92,.88),v*.6+i.c.g*.35);
float3 night=lerp(float3(.022,.034,.10),float3(.055,.075,.20),v*.6+i.c.g*.35);
return half4(lerp(day,night,_TedNight),saturate(a));}
ENDHLSL
}}}
