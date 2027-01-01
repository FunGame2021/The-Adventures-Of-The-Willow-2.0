using System;
using System.Collections.Generic;
using System.IO;
using Bundos.WaterSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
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

    [Header("Editor do jogo (LevelEditor)")]
    [Tooltip("Ligado no prefab de representacao do editor de niveis: mostra a caixa colorida, nao gera agua e abre a caixa de edicao com mover objetos + botao direito.")]
    public bool representacaoEditor;

    [Tooltip("Quadrado colorido da representacao no editor do jogo.")]
    public GameObject quadradoEditor;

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
    private GameObject painelEdicao;
    private float painelAbertoEm = -10f;
    private static ZoneBox caixaComPainelAberto;
    private float ultimoCliqueEsquerdo = -10f;
    private float inicioToque;
    private bool toqueLongoDisparado;
    private Vector3 ultimaPosicaoGuardada;
    private float proximaVerificacaoPosicao;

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
        if (representacaoEditor)
        {
            // Representacao no editor de niveis do jogo: recuperar
            // tipo/opcoes guardados e mostrar so a caixa colorida.
            RestaurarDadosGuardados();
            AplicarRepresentacaoEditor();
            ultimaPosicaoGuardada = transform.position;
        }
        else if (Application.isPlaying)
        {
            // Ao jogar/testar um nivel do editor, recuperar o
            // tipo/opcoes escolhidos na caixa de edicao. Nas cenas
            // normais do jogo vale o que esta no Inspector/prefab.
            string cena = UnityEngine.SceneManagement.SceneManager
                .GetActiveScene().name;
            if (cena.Contains("LevelEditor"))
                RestaurarDadosGuardados();
            AplicarRuntime();
        }
        else
            AplicarEditor();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying && !representacaoEditor)
            AplicarEditor();
    }

    private void OnValidate()
    {
        tamanho.x = Mathf.Max(0.5f, tamanho.x);
        tamanho.y = Mathf.Max(0.5f, tamanho.y);
        if (!Application.isPlaying && !representacaoEditor)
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


    // ---------- Editor do jogo (LevelEditor) ----------

    // Aplica tipo/tamanho/opcoes de uma vez (caixa de edicao do editor
    // do jogo ou codigo). O tamanho e codificado na escala do objeto
    // (tamanho base 10x4 x escala), porque e a escala que o editor de
    // niveis guarda/carrega genericamente para cada objeto colocado.
    public void AplicarConfiguracao(TipoDeZona novoTipo, Vector2 novoTamanho,
        bool novoReflexo, bool novasOndas, Color novaCor)
    {
        tipoDeZona = novoTipo;
        reflexoNoTopo = novoReflexo;
        ondasAnimadas = novasOndas;
        corDoCorpo = novaCor;
        novoTamanho.x = Mathf.Max(0.5f, novoTamanho.x);
        novoTamanho.y = Mathf.Max(0.5f, novoTamanho.y);
        transform.localScale = new Vector3(
            novoTamanho.x / Mathf.Max(0.5f, tamanho.x),
            novoTamanho.y / Mathf.Max(0.5f, tamanho.y), 1f);

        if (representacaoEditor)
        {
            AplicarRepresentacaoEditor();
            GuardarDados();
        }
        else if (Application.isPlaying)
        {
            tamanhoAbsorvido = false;
            AplicarRuntime();
        }
        else
            AplicarEditor();
    }

    private void AplicarRepresentacaoEditor()
    {
        // Como o Trigger do editor: raiz com tag "GameObject" para a
        // ferramenta de mover/selecionar a tratar como objeto do nivel,
        // collider solido do tamanho da caixa para apanhar cliques.
        gameObject.tag = "GameObject";
        gameObject.layer = LayerDefault;
        if (caixaCollider == null)
            caixaCollider = GetComponent<BoxCollider2D>();
        if (caixaCollider != null)
        {
            caixaCollider.isTrigger = false;
            caixaCollider.size = tamanho;
            caixaCollider.offset = Vector2.zero;
        }
        if (corpoAgua != null) corpoAgua.SetActive(false);
        if (superficieAgua != null) superficieAgua.SetActive(false);
        if (cameraReflexo != null) cameraReflexo.enabled = false;

        if (quadradoEditor != null)
        {
            quadradoEditor.SetActive(true);
            quadradoEditor.transform.localPosition = Vector3.zero;
            quadradoEditor.transform.localScale =
                new Vector3(tamanho.x, tamanho.y, 1f);
            SpriteRenderer rendererQuadrado =
                quadradoEditor.GetComponent<SpriteRenderer>();
            if (rendererQuadrado != null)
            {
                Color cor = CorDaZona();
                cor.a = 0.45f;
                rendererQuadrado.color = cor;
            }
        }
    }

    private bool PonteiroSobreCaixa(Vector2 posicaoEcra)
    {
        if (caixaCollider == null)
            caixaCollider = GetComponent<BoxCollider2D>();
        Camera camara = Camera.main;
        if (camara == null || caixaCollider == null)
            return false;
        Vector3 mundo = camara.ScreenToWorldPoint(
            new Vector3(posicaoEcra.x, posicaoEcra.y,
                        -camara.transform.position.z));
        // bounds ja inclui a escala do objeto (caixa redimensionada).
        return caixaCollider.bounds.Contains(
            new Vector3(mundo.x, mundo.y, caixaCollider.bounds.center.z));
    }

    private void Update()
    {
        if (!representacaoEditor || !Application.isPlaying)
            return;

        // Se a caixa foi movida com a ferramenta de mover, atualizar
        // a posicao guardada para o tipo/opcoes a acompanharem.
        if (Time.time >= proximaVerificacaoPosicao)
        {
            proximaVerificacaoPosicao = Time.time + 1f;
            if (Vector3.Distance(transform.position,
                    ultimaPosicaoGuardada) > 0.01f)
                GuardarDados();
        }

        // O projeto usa SO o novo Input System
        // (activeInputHandler: 1), por isso o Input antigo
        // (GetMouseButtonDown/mousePosition/touchCount) nunca
        // dispara. Ouvir Mouse/Touchscreen do Input System, como
        // o LevelEditorCamera ja faz.
        Mouse rato = Mouse.current;
        Vector2 posicaoRato = rato != null
            ? rato.position.ReadValue() : Vector2.zero;
        bool cliqueDireito = rato != null &&
            rato.rightButton.wasPressedThisFrame;
        bool cliqueEsquerdo = rato != null &&
            rato.leftButton.wasPressedThisFrame;

        // Painel aberto: clicar fora dele fecha (o clique que o
        // abriu nao conta, gracas a pequena espera inicial).
        if (painelEdicao != null)
        {
            if (Time.time - painelAbertoEm > 0.25f &&
                (cliqueDireito || cliqueEsquerdo) &&
                (EventSystem.current == null ||
                 !EventSystem.current.IsPointerOverGameObject()))
                FecharCaixaEdicao();
            return;
        }

        // Gesto principal: botao direito diretamente na caixa.
        // Nao depende do interruptor "mover objetos": o botao
        // direito nao coloca objetos, por isso abrir sempre que
        // o clique acerta na caixa nao colide com o adicionar.
        if (cliqueDireito && PonteiroSobreCaixa(posicaoRato))
        {
            AbrirCaixaEdicao();
            return;
        }

        // Alternativas dos seletores existentes: duplo clique
        // esquerdo (0,3 s) e toque longo (1,5 s).
        if (cliqueEsquerdo && PonteiroSobreCaixa(posicaoRato))
        {
            if (Time.time - ultimoCliqueEsquerdo <= 0.3f)
            {
                AbrirCaixaEdicao();
                return;
            }
            ultimoCliqueEsquerdo = Time.time;
        }

        Touchscreen ecraTatil = Touchscreen.current;
        if (ecraTatil != null)
        {
            var toque = ecraTatil.primaryTouch;
            if (toque.press.wasPressedThisFrame &&
                PonteiroSobreCaixa(toque.position.ReadValue()))
            {
                inicioToque = Time.time;
                toqueLongoDisparado = false;
            }
            else if (toque.press.isPressed && !toqueLongoDisparado &&
                     inicioToque > 0f &&
                     Time.time - inicioToque >= 1.5f &&
                     PonteiroSobreCaixa(toque.position.ReadValue()))
            {
                toqueLongoDisparado = true;
                AbrirCaixaEdicao();
            }
            if (!toque.press.isPressed)
                inicioToque = 0f;
        }
    }

    // ---------- Caixa de edicao (UI construida em codigo) ----------

    private static Font FontePainel()
    {
        Font fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fonte == null)
            fonte = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return fonte;
    }

    private Text CriarTexto(Transform pai, string texto, int tamanhoFonte,
        Vector2 posicao, Vector2 tamanhoCaixa, TextAnchor alinhamento)
    {
        GameObject objeto = new GameObject("Texto", typeof(RectTransform));
        objeto.transform.SetParent(pai, false);
        RectTransform rect = objeto.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicao;
        rect.sizeDelta = tamanhoCaixa;
        Text componente = objeto.AddComponent<Text>();
        componente.font = FontePainel();
        componente.fontSize = tamanhoFonte;
        componente.alignment = alinhamento;
        componente.color = Color.white;
        componente.text = texto;
        return componente;
    }

    private Button CriarBotao(Transform pai, string texto, Vector2 posicao,
        Vector2 tamanhoCaixa, UnityEngine.Events.UnityAction acao)
    {
        GameObject objeto = new GameObject("Botao", typeof(RectTransform));
        objeto.transform.SetParent(pai, false);
        RectTransform rect = objeto.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicao;
        rect.sizeDelta = tamanhoCaixa;
        Image imagem = objeto.AddComponent<Image>();
        imagem.color = new Color(0.25f, 0.45f, 0.75f, 1f);
        Button botao = objeto.AddComponent<Button>();
        botao.targetGraphic = imagem;
        if (acao != null)
            botao.onClick.AddListener(acao);
        CriarTexto(objeto.transform, texto, 20, Vector2.zero, tamanhoCaixa,
            TextAnchor.MiddleCenter);
        return botao;
    }

    private string NomeTipo(TipoDeZona tipo)
    {
        switch (tipo)
        {
            case TipoDeZona.Agua: return "Água (piscina)";
            case TipoDeZona.Escada: return "Escada";
            case TipoDeZona.Gelo: return "Gelo";
            case TipoDeZona.Peganhento: return "Peganhento";
            case TipoDeZona.Plataforma: return "Plataforma";
            case TipoDeZona.MorteImediata: return "Morte imediata";
            default: return tipo.ToString();
        }
    }

    private void AbrirCaixaEdicao()
    {
        if (painelEdicao != null)
            return;
        // Abrir uma caixa fecha a janela de outra.
        if (caixaComPainelAberto != null && caixaComPainelAberto != this)
            caixaComPainelAberto.FecharCaixaEdicao();
        try
        {
            ConstruirCaixaEdicao();
            caixaComPainelAberto = this;
            painelAbertoEm = Time.time;
        }
        catch (Exception erro)
        {
            // Se o painel falhar, a caixa continua a funcionar
            // como zona; o erro fica na consola para diagnostico.
            Debug.LogWarning("ZoneBox: nao consegui abrir a caixa " +
                "de edicao: " + erro.Message);
            if (painelEdicao != null)
                Destroy(painelEdicao);
            painelEdicao = null;
            if (caixaComPainelAberto == this)
                caixaComPainelAberto = null;
        }
    }

    private void ConstruirCaixaEdicao()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            // Modulo do novo Input System (o StandaloneInputModule
            // antigo nao recebe cliques neste projeto).
            GameObject eventos = new GameObject("EventSystem",
                typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventos.transform.SetParent(transform, false);
        }

        painelEdicao = new GameObject("CaixaEdicaoZoneBox",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        Canvas canvas = painelEdicao.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        painelEdicao.GetComponent<CanvasScaler>().uiScaleMode =
            CanvasScaler.ScaleMode.ScaleWithScreenSize;
        painelEdicao.GetComponent<CanvasScaler>().referenceResolution =
            new Vector2(1920f, 1080f);

        GameObject fundo = new GameObject("Fundo", typeof(RectTransform));
        fundo.transform.SetParent(painelEdicao.transform, false);
        RectTransform rectFundo = fundo.GetComponent<RectTransform>();
        rectFundo.anchorMin = rectFundo.anchorMax = new Vector2(0.5f, 0.5f);
        rectFundo.sizeDelta = new Vector2(560f, 620f);
        fundo.AddComponent<Image>().color =
            new Color(0.08f, 0.1f, 0.16f, 0.95f);
        Transform painel = fundo.transform;

        CriarTexto(painel, "Caixa de Zona / Piscina", 30,
            new Vector2(0f, 260f), new Vector2(520f, 50f),
            TextAnchor.MiddleCenter);

        Text textoTipo = CriarTexto(painel, "", 24,
            new Vector2(0f, 195f), new Vector2(520f, 45f),
            TextAnchor.MiddleCenter);
        Text textoTamanho = CriarTexto(painel, "", 24,
            new Vector2(0f, 105f), new Vector2(520f, 45f),
            TextAnchor.MiddleCenter);
        Text textoReflexo = null;
        Text textoOndas = null;
        Text textoCor = null;

        Action atualizar = () =>
        {
            Vector2 efetivo = TamanhoEfetivo;
            textoTipo.text = "Tipo: " + NomeTipo(tipoDeZona);
            textoTamanho.text = "Tamanho: " + efetivo.x.ToString("0.#") +
                " x " + efetivo.y.ToString("0.#");
            if (textoReflexo != null)
                textoReflexo.text = "Reflexo no topo: " +
                    (reflexoNoTopo ? "Ligado" : "Desligado");
            if (textoOndas != null)
                textoOndas.text = "Ondas: " +
                    (ondasAnimadas ? "Ligadas" : "Desligadas");
            if (textoCor != null)
                textoCor.text = "Cor da água: " + NomeCor(corDoCorpo);
        };

        CriarBotao(painel, "<", new Vector2(-200f, 140f),
            new Vector2(70f, 55f), () =>
            {
                int total = Enum.GetValues(typeof(TipoDeZona)).Length;
                AplicarConfiguracao(
                    (TipoDeZona)(((int)tipoDeZona + total - 1) % total),
                    TamanhoEfetivo, reflexoNoTopo, ondasAnimadas, corDoCorpo);
                atualizar();
            });
        CriarBotao(painel, ">", new Vector2(200f, 140f),
            new Vector2(70f, 55f), () =>
            {
                int total = Enum.GetValues(typeof(TipoDeZona)).Length;
                AplicarConfiguracao(
                    (TipoDeZona)(((int)tipoDeZona + 1) % total),
                    TamanhoEfetivo, reflexoNoTopo, ondasAnimadas, corDoCorpo);
                atualizar();
            });

        // Largura / altura em passos de 0,5 unidades.
        string[] rotulos = { "Largura -", "Largura +", "Altura -", "Altura +" };
        for (int i = 0; i < 4; i++)
        {
            int indice = i;
            CriarBotao(painel, rotulos[i],
                new Vector2(i % 2 == 0 ? -140f : 140f, i < 2 ? 45f : -25f),
                new Vector2(240f, 55f), () =>
                {
                    Vector2 novo = TamanhoEfetivo;
                    if (indice == 0) novo.x -= 0.5f;
                    if (indice == 1) novo.x += 0.5f;
                    if (indice == 2) novo.y -= 0.5f;
                    if (indice == 3) novo.y += 0.5f;
                    AplicarConfiguracao(tipoDeZona, novo, reflexoNoTopo,
                        ondasAnimadas, corDoCorpo);
                    atualizar();
                });
        }

        textoReflexo = CriarTexto(painel, "", 22,
            new Vector2(-90f, -105f), new Vector2(340f, 45f),
            TextAnchor.MiddleLeft);
        CriarBotao(painel, "Alternar", new Vector2(190f, -105f),
            new Vector2(150f, 50f), () =>
            {
                AplicarConfiguracao(tipoDeZona, TamanhoEfetivo,
                    !reflexoNoTopo, ondasAnimadas, corDoCorpo);
                atualizar();
            });

        textoOndas = CriarTexto(painel, "", 22,
            new Vector2(-90f, -170f), new Vector2(340f, 45f),
            TextAnchor.MiddleLeft);
        CriarBotao(painel, "Alternar", new Vector2(190f, -170f),
            new Vector2(150f, 50f), () =>
            {
                AplicarConfiguracao(tipoDeZona, TamanhoEfetivo,
                    reflexoNoTopo, !ondasAnimadas, corDoCorpo);
                atualizar();
            });

        textoCor = CriarTexto(painel, "", 22,
            new Vector2(-90f, -235f), new Vector2(340f, 45f),
            TextAnchor.MiddleLeft);
        CriarBotao(painel, "Mudar", new Vector2(190f, -235f),
            new Vector2(150f, 50f), () =>
            {
                AplicarConfiguracao(tipoDeZona, TamanhoEfetivo,
                    reflexoNoTopo, ondasAnimadas, ProximaCor(corDoCorpo));
                atualizar();
            });

        atualizar();
        CriarBotao(painel, "Fechar", new Vector2(0f, -290f + 35f),
            new Vector2(220f, 55f), FecharCaixaEdicao);
        // Fundo um pouco mais alto para caber o botao Fechar.
        rectFundo.sizeDelta = new Vector2(560f, 660f);
    }

    private void FecharCaixaEdicao()
    {
        GuardarDados();
        if (painelEdicao != null)
            Destroy(painelEdicao);
        painelEdicao = null;
        if (caixaComPainelAberto == this)
            caixaComPainelAberto = null;
    }

    private static readonly Color[] CoresAgua =
    {
        Color.white,
        new Color(0.6f, 0.85f, 1f, 1f),
        new Color(0.5f, 1f, 0.85f, 1f),
        new Color(0.4f, 0.6f, 1f, 1f),
        new Color(0.8f, 0.7f, 1f, 1f)
    };

    private string NomeCor(Color cor)
    {
        string[] nomes = { "Natural", "Azul claro", "Verde-água",
                           "Azul", "Roxo" };
        for (int i = 0; i < CoresAgua.Length; i++)
            if (CoresAgua[i] == cor)
                return nomes[i];
        return "Personalizada";
    }

    private Color ProximaCor(Color cor)
    {
        for (int i = 0; i < CoresAgua.Length; i++)
            if (CoresAgua[i] == cor)
                return CoresAgua[(i + 1) % CoresAgua.Length];
        return CoresAgua[0];
    }

    // ---------- Persistencia tipo/opcoes ----------
    // O formato de nivel do editor guarda genericamente nome, posicao
    // e escala de cada objeto; o tamanho da caixa vai na escala. O
    // tipo e as opcoes da agua ficam num ficheiro lateral em
    // persistentDataPath, indexado pela posicao da caixa, para nao
    // alterar o formato de nivel existente (niveis antigos carregam
    // na mesma; sem ficheiro lateral, a caixa nasce como Agua).

    [Serializable]
    private class DadosCaixa
    {
        public float x;
        public float y;
        public int tipo;
        public bool reflexo;
        public bool ondas;
        public float corR;
        public float corG;
        public float corB;
        public float corA;
    }

    [Serializable]
    private class ListaDadosCaixa
    {
        public List<DadosCaixa> caixas = new List<DadosCaixa>();
    }

    private static string CaminhoDados()
    {
        return Path.Combine(Application.persistentDataPath,
            "ZoneBoxEditorData.json");
    }

    private static ListaDadosCaixa LerDados()
    {
        try
        {
            string caminho = CaminhoDados();
            if (File.Exists(caminho))
            {
                ListaDadosCaixa lista = JsonUtility.FromJson<ListaDadosCaixa>(
                    File.ReadAllText(caminho));
                if (lista != null && lista.caixas != null)
                    return lista;
            }
        }
        catch (Exception) { }
        return new ListaDadosCaixa();
    }

    private DadosCaixa EncontrarDados(ListaDadosCaixa lista, Vector3 posicao)
    {
        DadosCaixa melhor = null;
        float melhorDistancia = 0.75f;
        foreach (DadosCaixa dados in lista.caixas)
        {
            float distancia = Vector2.Distance(posicao,
                new Vector2(dados.x, dados.y));
            if (distancia < melhorDistancia)
            {
                melhorDistancia = distancia;
                melhor = dados;
            }
        }
        return melhor;
    }

    private void RestaurarDadosGuardados()
    {
        DadosCaixa dados = EncontrarDados(LerDados(), transform.position);
        if (dados == null)
            return;
        tipoDeZona = (TipoDeZona)Mathf.Clamp(dados.tipo, 0,
            Enum.GetValues(typeof(TipoDeZona)).Length - 1);
        reflexoNoTopo = dados.reflexo;
        ondasAnimadas = dados.ondas;
        corDoCorpo = new Color(dados.corR, dados.corG, dados.corB,
            dados.corA <= 0f ? 1f : dados.corA);
    }

    private void GuardarDados()
    {
        try
        {
            ListaDadosCaixa lista = LerDados();
            DadosCaixa dados = EncontrarDados(lista, ultimaPosicaoGuardada);
            if (dados == null)
                dados = EncontrarDados(lista, transform.position);
            if (dados == null)
            {
                dados = new DadosCaixa();
                lista.caixas.Add(dados);
            }
            dados.x = transform.position.x;
            dados.y = transform.position.y;
            dados.tipo = (int)tipoDeZona;
            dados.reflexo = reflexoNoTopo;
            dados.ondas = ondasAnimadas;
            dados.corR = corDoCorpo.r;
            dados.corG = corDoCorpo.g;
            dados.corB = corDoCorpo.b;
            dados.corA = corDoCorpo.a;
            File.WriteAllText(CaminhoDados(), JsonUtility.ToJson(lista));
            ultimaPosicaoGuardada = transform.position;
        }
        catch (Exception) { }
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
