using Bundos.WaterSystem;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Caixa de zona pronta a arrastar para a cena.
//
// Como usar: arrastar o prefab CaixaDeZona para a cena, posicionar e
// escalonar (ferramenta de escala do editor) ou mudar o campo Tamanho no
// Inspector. Escolher o Tipo De Zona. Ao jogar, a caixa configura sozinha
// a tag, a layer e o collider que o PlayerController reconhece:
//   Agua          -> trigger, tag "water", layer Water (4); gera corpo
//                    translucido + superficie animada com reflexo no topo.
//   Escada        -> trigger, tag "Ladder".
//   Gelo          -> collider SOLIDO, tag "IcePlatform", layer Ground (6).
//                    Escalonar como uma placa fina para pisar por cima.
//   Peganhento    -> collider SOLIDO, tag "StickyPlatform", layer Ground.
//   Plataforma    -> collider SOLIDO, tag "MovingPlatform", layer
//                    GroundPlatform (26). Se o objeto for movido/animado,
//                    o jogador e transportado como nas plataformas moveis.
//   MorteImediata -> trigger, tag "immediate_death".
//
// A escala do transform e o campo Tamanho multiplicam-se. Em runtime a
// escala e absorvida no tamanho e reposta a 1, para nao distorcer as
// ondas nem o reflexo da agua. Cada piscina cria a sua RenderTexture e
// clona o material da superficie, por isso varias piscinas na mesma cena
// nao partilham o reflexo umas das outras.
[ExecuteAlways]
[RequireComponent(typeof(BoxCollider2D))]
public class ZoneBox : MonoBehaviour
{
    public enum TipoDeZona
    {
        [InspectorName("Água (piscina)")]
        Agua = 0,
        [InspectorName("Escada")]
        Escada = 1,
        [InspectorName("Gelo (sólido, pisar por cima)")]
        Gelo = 2,
        [InspectorName("Peganhento / sticky (sólido)")]
        Peganhento = 3,
        [InspectorName("Plataforma (sólida)")]
        Plataforma = 4,
        [InspectorName("Morte imediata")]
        MorteImediata = 5
    }

    [Header("Zona")]
    [Tooltip("O que esta caixa faz quando o jogador la entra / a pisa.")]
    public TipoDeZona tipoDeZona = TipoDeZona.Agua;

    [Tooltip("Largura e altura da caixa em unidades. Tambem podes escalonar o objeto no editor: os dois multiplicam-se.")]
    public Vector2 tamanho = new Vector2(10f, 4f);

    [Header("Água")]
    [Tooltip("Reflexo no topo da agua, estilo SuperTux (camara + RenderTexture proprias desta piscina).")]
    public bool reflexoNoTopo = true;

    [Tooltip("Ondas animadas e splash ao entrar/sair da agua.")]
    public bool ondasAnimadas = true;

    [Tooltip("Cor do corpo da agua (multiplica a textura existente).")]
    public Color corDoCorpo = Color.white;

    [Header("Referências (já ligadas no prefab)")]
    public GameObject corpoAgua;
    public GameObject superficieAgua;
    public Camera cameraReflexo;
    public Material materialSuperficie;
    public Material materialCorpo;
    public GameObject particulasSplash;

    // Layers do projeto (TagManager): Water=4, Ground=6, GroundPlatform=26.
    private const int LayerWater = 4;
    private const int LayerGround = 6;
    private const int LayerGroundPlatform = 26;
    private const int LayerDefault = 0;

    // Enquadramento do reflexo igual ao WaterTop original: camara
    // ortografica centrada na superficie, a ver ~3.76 unidades acima e
    // abaixo da linha de agua.
    private const float AlturaVisivelReflexo = 7.52f;

    private BoxCollider2D caixaCollider;
    private RenderTexture texturaReflexo;
    private Material materialSuperficieInstancia;
    private bool tamanhoAbsorvido;

    private Vector2 TamanhoEfetivo
    {
        get
        {
            Vector3 escala = transform.lossyScale;
            return new Vector2(
                Mathf.Max(0.5f, Mathf.Abs(tamanho.x * escala.x)),
                Mathf.Max(0.5f, Mathf.Abs(tamanho.y * escala.y)));
        }
    }

    private bool EhAgua => tipoDeZona == TipoDeZona.Agua;

    private void Awake()
    {
        if (Application.isPlaying)
            AplicarRuntime();
        else
            AplicarEditor();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
            AplicarEditor();
    }

    private void OnValidate()
    {
        tamanho.x = Mathf.Max(0.5f, tamanho.x);
        tamanho.y = Mathf.Max(0.5f, tamanho.y);
        if (!Application.isPlaying)
            AplicarEditor();
    }

    private void OnDestroy()
    {
        if (texturaReflexo != null)
        {
            texturaReflexo.Release();
            Destroy(texturaReflexo);
        }
        if (materialSuperficieInstancia != null)
            Destroy(materialSuperficieInstancia);
    }

    // ---------- Configuracao comum ----------

    private void ConfigurarCaixa(Vector2 tamanhoFinal)
    {
        if (caixaCollider == null)
            caixaCollider = GetComponent<BoxCollider2D>();
        if (caixaCollider == null)
            return;

        caixaCollider.size = tamanhoFinal;
        caixaCollider.offset = Vector2.zero;

        switch (tipoDeZona)
        {
            case TipoDeZona.Agua:
                gameObject.tag = "water";
                gameObject.layer = LayerWater;
                caixaCollider.isTrigger = true;
                break;
            case TipoDeZona.Escada:
                gameObject.tag = "Ladder";
                gameObject.layer = LayerDefault;
                caixaCollider.isTrigger = true;
                break;
            case TipoDeZona.Gelo:
                gameObject.tag = "IcePlatform";
                gameObject.layer = LayerGround;
                caixaCollider.isTrigger = false;
                break;
            case TipoDeZona.Peganhento:
                gameObject.tag = "StickyPlatform";
                gameObject.layer = LayerGround;
                caixaCollider.isTrigger = false;
                break;
            case TipoDeZona.Plataforma:
                gameObject.tag = "MovingPlatform";
                gameObject.layer = LayerGroundPlatform;
                caixaCollider.isTrigger = false;
                break;
            case TipoDeZona.MorteImediata:
                gameObject.tag = "immediate_death";
                gameObject.layer = LayerDefault;
                caixaCollider.isTrigger = true;
                break;
        }
    }

    // Posiciona corpo/superficie/camara para um tamanho dado, em
    // coordenadas locais centradas na caixa (origem no centro).
    private void PosicionarAgua(Vector2 tamanhoFinal)
    {
        float largura = tamanhoFinal.x;
        float altura = tamanhoFinal.y;
        float superficieY = altura * 0.5f;

        if (corpoAgua != null)
        {
            corpoAgua.SetActive(EhAgua);
            corpoAgua.transform.localPosition = Vector3.zero;
            corpoAgua.transform.localRotation = Quaternion.identity;
            // Sprite quadrado 1x1 centrado: a escala e o tamanho do corpo.
            corpoAgua.transform.localScale = new Vector3(largura, altura, 1f);
            SpriteRenderer corpoRenderer = corpoAgua.GetComponent<SpriteRenderer>();
            if (corpoRenderer != null)
            {
                if (materialCorpo != null)
                    corpoRenderer.sharedMaterial = materialCorpo;
                corpoRenderer.color = corDoCorpo;
            }
        }

        if (superficieAgua != null)
        {
            superficieAgua.SetActive(EhAgua);
            // A mesh do Water.cs nasce no canto inferior esquerdo, com
            // (numSprings-1) de largura e 1 de altura, topo em y=1.
            int molas = Mathf.Max(2, Mathf.RoundToInt(largura) + 1);
            float larguraMesh = molas - 1;
            superficieAgua.transform.localPosition =
                new Vector3(-largura * 0.5f, superficieY - 1f, 0f);
            superficieAgua.transform.localRotation = Quaternion.identity;
            // Escala X fina para a mesh cobrir exatamente a largura da
            // caixa mesmo quando esta nao e um numero inteiro.
            superficieAgua.transform.localScale =
                new Vector3(largura / larguraMesh, 1f, 1f);

            Water agua = superficieAgua.GetComponent<Water>();
            if (agua != null)
            {
                agua.numSprings = molas;
                agua.interactive = ondasAnimadas && particulasSplash != null;
                agua.hasConstantWaves = ondasAnimadas;
                if (particulasSplash != null)
                    agua.splashParticle = particulasSplash;
                if (!Application.isPlaying &&
                    (agua.vertices == null || agua.vertices.Length != molas * 2))
                {
                    // Pre-visualizacao da mesh no editor.
                    agua.Initialize();
                    agua.CreateShape();
                    agua.UpdateMesh();
                }
            }

            BoxCollider2D superficieCollider =
                superficieAgua.GetComponent<BoxCollider2D>();
            if (superficieCollider != null)
            {
                // Trigger proprio da superficie: e ele que dispara o
                // splash/ripple do Water.cs e conta como volume de agua.
                superficieCollider.isTrigger = true;
                superficieCollider.size = new Vector2(larguraMesh, 1f);
                superficieCollider.offset = new Vector2(larguraMesh * 0.5f, 0.5f);
            }
            superficieAgua.tag = "water";
            superficieAgua.layer = LayerWater;
        }

        if (cameraReflexo != null)
        {
            cameraReflexo.transform.localPosition =
                new Vector3(0f, superficieY, -1f);
            cameraReflexo.transform.localRotation = Quaternion.identity;
            cameraReflexo.orthographic = true;
            cameraReflexo.orthographicSize = AlturaVisivelReflexo * 0.5f;
            // Excluir a layer Water para a camara nao renderizar a
            // propria agua (mesma mascara do WaterTop original).
            cameraReflexo.cullingMask = 536870895;
            if (!Application.isPlaying)
                cameraReflexo.enabled = false;
        }
    }

    // ---------- Editor ----------

    private void AplicarEditor()
    {
        // No editor o collider usa o campo Tamanho; a escala do objeto
        // multiplica-o visualmente, como qualquer outro objeto.
        ConfigurarCaixa(tamanho);
        PosicionarAgua(tamanho);
    }

    // ---------- Runtime ----------

    private void AplicarRuntime()
    {
        Vector2 tamanhoFinal = TamanhoEfetivo;

        // Absorver a escala no tamanho e repor a 1: a partir daqui a
        // geometria gerada (ondas, reflexo, colliders) nao fica distorcida.
        if (!tamanhoAbsorvido)
        {
            tamanho = tamanhoFinal;
            transform.localScale = Vector3.one;
            tamanhoAbsorvido = true;
        }

        ConfigurarCaixa(tamanhoFinal);
        PosicionarAgua(tamanhoFinal);

        if (!EhAgua)
        {
            if (cameraReflexo != null)
                cameraReflexo.enabled = false;
            return;
        }

        ConfigurarReflexo(tamanhoFinal);
    }

    private void ConfigurarReflexo(Vector2 tamanhoFinal)
    {
        if (superficieAgua == null)
            return;

        MeshRenderer superficieRenderer =
            superficieAgua.GetComponent<MeshRenderer>();
        if (superficieRenderer == null)
            return;

        if (!reflexoNoTopo || cameraReflexo == null || materialSuperficie == null)
        {
            // Sem reflexo: a superficie usa o material do corpo, que nao
            // amostra RenderTexture nenhuma.
            if (materialCorpo != null)
                superficieRenderer.sharedMaterial = materialCorpo;
            if (cameraReflexo != null)
                cameraReflexo.enabled = false;
            return;
        }

        // RenderTexture e material proprios desta piscina: varias
        // piscinas na mesma cena nao partilham o reflexo.
        int larguraTextura = Mathf.Clamp(
            Mathf.RoundToInt(tamanhoFinal.x * 80f), 400, 1920);
        int alturaTextura = Mathf.Clamp(
            Mathf.RoundToInt(larguraTextura * AlturaVisivelReflexo /
                             Mathf.Max(1f, tamanhoFinal.x)), 200, 1200);

        texturaReflexo = new RenderTexture(larguraTextura, alturaTextura, 16)
        {
            name = "ReflexoAgua_" + gameObject.name,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texturaReflexo.Create();

        materialSuperficieInstancia = new Material(materialSuperficie);
        if (materialSuperficieInstancia.HasProperty("_RenderTexture"))
            materialSuperficieInstancia.SetTexture(
                "_RenderTexture", texturaReflexo);
        superficieRenderer.sharedMaterial = materialSuperficieInstancia;

        cameraReflexo.targetTexture = texturaReflexo;
        cameraReflexo.enabled = true;
    }

    // ---------- Gizmos ----------

    private Color CorDaZona()
    {
        switch (tipoDeZona)
        {
            case TipoDeZona.Agua: return new Color(0.2f, 0.6f, 1f, 0.25f);
            case TipoDeZona.Escada: return new Color(1f, 0.8f, 0.2f, 0.25f);
            case TipoDeZona.Gelo: return new Color(0.7f, 0.95f, 1f, 0.35f);
            case TipoDeZona.Peganhento: return new Color(0.4f, 1f, 0.4f, 0.3f);
            case TipoDeZona.Plataforma: return new Color(1f, 0.5f, 0.2f, 0.3f);
            case TipoDeZona.MorteImediata: return new Color(1f, 0.2f, 0.2f, 0.3f);
            default: return Color.white;
        }
    }

    private void OnDrawGizmos()
    {
        Vector2 tamanhoFinal = TamanhoEfetivo;
        Color cor = CorDaZona();

        Gizmos.color = cor;
        Gizmos.DrawCube(transform.position,
            new Vector3(tamanhoFinal.x, tamanhoFinal.y, 0.1f));
        Gizmos.color = new Color(cor.r, cor.g, cor.b, 0.9f);
        Gizmos.DrawWireCube(transform.position,
            new Vector3(tamanhoFinal.x, tamanhoFinal.y, 0.1f));

        if (EhAgua)
        {
            // Linha da superficie: e aqui que fica o reflexo.
            float y = transform.position.y + tamanhoFinal.y * 0.5f;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(
                new Vector3(transform.position.x - tamanhoFinal.x * 0.5f, y, transform.position.z),
                new Vector3(transform.position.x + tamanhoFinal.x * 0.5f, y, transform.position.z));
        }
    }

    private void OnDrawGizmosSelected()
    {
#if UNITY_EDITOR
        Vector2 tamanhoFinal = TamanhoEfetivo;
        Handles.Label(
            transform.position + Vector3.up * (tamanhoFinal.y * 0.5f + 0.4f),
            tipoDeZona + "  " + tamanhoFinal.x.ToString("0.#") +
            " x " + tamanhoFinal.y.ToString("0.#"));
#endif
    }
}
