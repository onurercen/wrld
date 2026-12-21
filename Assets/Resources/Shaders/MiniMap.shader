// Mini harita: dokuyu daire biçiminde kırpar, kenarına sarı çerçeve çizer (JS: #map border-radius:50%, border:3px rgba(255,201,40,.85)).
Shader "AsfaltSehir/MiniMap"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Border ("Çerçeve (yarıçapa oran)", Float) = 0.04
        _BorderColor ("Çerçeve rengi", Color) = (1, 0.788, 0.157, 0.85)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Border; fixed4 _BorderColor;
            fixed4 frag (v2f_img i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2;
                float aa = max(fwidth(r), 1e-4);
                fixed4 c = tex2D(_MainTex, i.uv);
                float b = smoothstep(1 - _Border - aa, 1 - _Border, r);
                c.rgb = lerp(c.rgb, _BorderColor.rgb, b * _BorderColor.a);
                c.a = 1 - smoothstep(1 - aa, 1, r);
                return c;
            }
            ENDCG
        }
    }
}
