using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zonk.UI.Views;

namespace Zonk.UI.Windows
{
    /// <summary>
    /// Подсказка обучения: табличка сверху с текстом и кнопкой «Понятно». Не модальная: у корня нет картинки,
    /// поэтому нажатия мимо таблички проходят в игру. Открывает и закрывает TutorialDirector.
    /// Подсказка с целью — один шаг и одно действие: таблички нет, экран темнее, вокруг цели круг (шейдер Zonk/UiSpotlight),
    /// над кругом стрелка и короткая надпись. Следует за целью при движении камеры и не ловит нажатия: застрять негде,
    /// закрывает её само действие игрока. Стрелки, затемнения и надписи может не быть в старом префабе: тогда только табличка.
    /// </summary>
    public sealed class TutorialTipWindow : UiWindow
    {
        public override bool PlaysOpenSound => false;

        private const float CaptionRoom = 140f;

        private static readonly int CenterId = Shader.PropertyToID("_Center");
        private static readonly int HalfSizeId = Shader.PropertyToID("_HalfSize");
        private static readonly int CornerId = Shader.PropertyToID("_Corner");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int ExtraCirclesId = Shader.PropertyToID("_ExtraCircles");
        private static readonly int ExtraCountId = Shader.PropertyToID("_ExtraCount");

        // Столько же в шейдере Zonk/UiSpotlight: шесть костей — главный круг и пять дополнительных.
        private const int MaxExtraCircles = 5;

        [SerializeField] private TMP_Text _text;
        [SerializeField] private UiButtonView _ok;

        [Tooltip("Стрелка: острие в нижней точке (pivot)")]
        [SerializeField] private RectTransform _pointer;

        [Tooltip("Затемнение на весь экран с кругом вокруг цели")]
        [SerializeField] private Image _spotlight;

        [Tooltip("Короткая надпись над стрелкой, дочерняя у стрелки")]
        [SerializeField] private TMP_Text _caption;

        [Tooltip("Подложка под надписью (соседняя, ниже по порядку): надпись не смешивается с кнопками под ней. Нет — без подложки")]
        [SerializeField] private RectTransform _captionPlate;

        [Tooltip("Запас подложки вокруг текста надписи: по бокам и сверху-снизу")]
        [SerializeField] private Vector2 _captionPlatePadding = new Vector2(30f, 16f);

        [Header("Светлый вид (07.12): рамка — картинка таблички, внутри линия и бумага. Нет в старом префабе — тёмный вид")]
        [SerializeField] private Image _frame;
        [SerializeField] private Image _frameAccent;
        [SerializeField] private Image _paper;

        [Tooltip("Надпись над стрелкой в той же рамке: подложка — рамка, внутри линия и бумага. Нет — подложка одним цветом")]
        [SerializeField] private Image _captionAccent;
        [SerializeField] private Image _captionPaper;

        [Tooltip("На затемнении: ловит нажатия мимо цели. Нет в старом префабе — нажатия проходят, как раньше")]
        [SerializeField] private TipClickBlocker _blocker;

        [Tooltip("Табличка: у подсказки с целью не показывается")]
        [SerializeField] private GameObject _panel;

        [Header("Объяснение: табличка рядом с целью (TutorialStep.KeepText)")]
        [Tooltip("Размер таблички, единицы канваса")]
        [SerializeField] private Vector2 _explainSize = new Vector2(700f, 300f);

        [Tooltip("Размер текста: от и до (автоподбор)")]
        [SerializeField] private Vector2 _explainFont = new Vector2(22f, 32f);

        [Tooltip("Отступ текста от краёв таблички")]
        [SerializeField] private float _explainPadding = 26f;

        [Tooltip("Место под кнопкой «Понятно» внизу таблички")]
        [SerializeField] private float _explainButtonRoom = 110f;

        [Tooltip("Зазор между целью и табличкой")]
        [SerializeField] private float _explainGap = 36f;

        [Tooltip("Отступ таблички от края экрана")]
        [SerializeField] private float _explainMargin = 24f;

        [Tooltip("Сколько секунд табличка «выпрыгивает». 0 — сразу")]
        [SerializeField] private float _explainPop = 0.35f;


        [Tooltip("Запас круга вокруг точки стола: 1 — впритык")]
        [SerializeField] private float _focusPadding = 1.25f;

        [Tooltip("Запас рамки вокруг элемента интерфейса, единицы канваса")]
        [SerializeField] private float _rectPadding = 12f;

        [Tooltip("Скругление рамки вокруг элемента интерфейса, единицы канваса")]
        [SerializeField] private float _rectCorner = 24f;

        private static readonly Vector3[] Corners = new Vector3[4];

        private readonly Vector3[] _extraPoints = new Vector3[MaxExtraCircles];
        private readonly Vector4[] _extraCircles = new Vector4[MaxExtraCircles];
        private int _extraCount;

        private RectTransform _targetRect;
        private RectTransform _targetRectSecond;
        private Camera _worldCamera;
        private Vector3 _targetPoint;
        private float _targetRadius;
        private bool _area;
        private Vector3 _areaHalfX;
        private Vector3 _areaHalfZ;
        private static readonly Vector3[] AreaCorners = new Vector3[4];
        private Canvas _canvas;
        private Material _material;
        private bool _hasTarget;
        private bool _keepText;
        private RectTransform _panelRect;
        private Button _targetButton;

        // У подсказки с целью кнопки не видно, а «Назад» всё равно должна её закрыть: иначе пауза не откроется.
        public override void OnBackPressed()
        {
            RequestClose();
        }

#if UNITY_EDITOR
        public bool EditorHasFocus => _spotlight != null && _caption != null && _pointer != null && _panel != null;

        public void EditorSetupFocus(RectTransform pointer, Image spotlight, TMP_Text caption, GameObject panel)
        {
            _panel = panel;
            _pointer = pointer;
            _spotlight = spotlight;
            _caption = caption;
        }

        public bool EditorHasCaptionPlate => _captionPlate != null;

        public bool EditorHasCaptionPaper => _captionPaper != null;

        public void EditorSetupCaptionPaper(Image accent, Image paper)
        {
            _captionAccent = accent;
            _captionPaper = paper;
        }

        public void EditorSetupCaptionPlate(RectTransform plate)
        {
            _captionPlate = plate;
        }

        public void EditorSetup(TMP_Text text, UiButtonView ok)
        {
            _text = text;
            _ok = ok;
        }
#endif

        private void Awake()
        {
            _ok.OnClick(RequestClose);
            if (_pointer != null)
                _pointer.gameObject.SetActive(false);
            if (_spotlight != null)
            {
                // Своя копия: центр и радиус меняются каждый кадр, ассет материала трогать нельзя.
                _material = new Material(_spotlight.material);
                _spotlight.material = _material;
                _spotlight.gameObject.SetActive(false);
            }

            if (_caption != null)
                _caption.gameObject.SetActive(false);
            if (_captionPlate != null)
                _captionPlate.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_targetButton != null)
                _targetButton.onClick.RemoveListener(RequestClose);
            if (_material != null)
                Destroy(_material);
        }

        /// <summary>Выделение в текстах подсказок (Texts.csv): жёлтый тёмного вида. На светлой бумаге меняется на TipTitle.</summary>
        private const string TextHighlight = "#FFC83D";

        private string _titleHex = "FFC83D";

        public bool EditorHasPaper => _paper != null;

        public bool EditorHasBlocker => _blocker != null;

        public void EditorSetupBlocker(TipClickBlocker blocker)
        {
            _blocker = blocker;
        }

        public void EditorSetupPaper(Image frame, Image accent, Image paper)
        {
            _frame = frame;
            _frameAccent = accent;
            _paper = paper;
        }

        /// <summary>Цвета светлой таблички из палитры. Задаётся до Setup. Без бумаги в префабе — прежний тёмный вид.</summary>
        public void ApplyStyle(UiPalette palette)
        {
            if (palette == null || _paper == null)
                return;

            _titleHex = ColorUtility.ToHtmlStringRGB(palette.TipTitle);
            if (_frame != null)
                _frame.color = palette.TipInk;
            if (_frameAccent != null)
                _frameAccent.color = palette.TipAccent;
            _paper.color = palette.TipPaper;
            _text.color = palette.TipText;
            // Надпись тёмная на светлом (07.12, видео автора: оранжевый с обводкой на светлом сливался в кашу).
            if (_caption != null)
                _caption.color = palette.TipText;
            if (_captionPlate != null && _captionPlate.TryGetComponent<Image>(out var plate))
                plate.color = _captionPaper != null ? palette.TipInk : palette.TipPaper;
            if (_captionAccent != null)
                _captionAccent.color = palette.TipAccent;
            if (_captionPaper != null)
                _captionPaper.color = palette.TipPaper;
        }

        public void Setup(string text)
        {
            _text.text = _titleHex == "FFC83D" || string.IsNullOrEmpty(text) ? text : text.Replace(TextHighlight, "#" + _titleHex);
            _ok.SetText(T("tutorial.ok"));
        }

        /// <summary>Надпись над стрелкой. Пусто — без надписи.</summary>
        public void SetCaption(string caption)
        {
            if (_caption == null)
                return;

            _caption.text = caption;
            var visible = !string.IsNullOrEmpty(caption);
            _caption.gameObject.SetActive(visible);
            if (_captionPlate != null)
                _captionPlate.gameObject.SetActive(visible);
            if (visible)
            {
                // Размер текста нужен сразу: подложка ложится по нему (автоподбор размера уже применён).
                _caption.ForceMeshUpdate();
                FitCaptionPlate();
            }
        }

        /// <summary>Подложка по границам текста надписи, с запасом. Зовётся при смене текста и сдвиге надписи.</summary>
        private void FitCaptionPlate()
        {
            if (_captionPlate == null || _caption == null || !_caption.gameObject.activeSelf)
                return;

            var bounds = _caption.textBounds;
            var captionRect = _caption.rectTransform;
            _captionPlate.anchorMin = captionRect.anchorMin;
            _captionPlate.anchorMax = captionRect.anchorMax;
            _captionPlate.pivot = new Vector2(0.5f, 0.5f);
            _captionPlate.anchoredPosition = captionRect.anchoredPosition + (Vector2)bounds.center;
            _captionPlate.sizeDelta = (Vector2)bounds.size + _captionPlatePadding * 2f;
        }

        /// <summary>
        /// Объяснение (TutorialStep.KeepText): крупная табличка рядом с целью, а не полоска внизу экрана — взгляд игрока
        /// уже на круге и стрелке, текст должен быть там же. Заголовок (надпись шага) — жёлтым первой строкой таблички,
        /// надпись над стрелкой не показывается. Табличка «выпрыгивает». Задаётся после Setup и SetCaption, до PointAt.
        /// </summary>
        public void KeepText(bool keep)
        {
            _keepText = keep;
            if (!keep || _panel == null)
                return;

            var title = _caption != null && _caption.gameObject.activeSelf ? _caption.text : null;
            SetCaption(null);
            if (!string.IsNullOrEmpty(title))
                _text.text = "<size=120%><b><color=#" + _titleHex + ">" + title +
                             "</color></b></size>\n" + _text.text;

            _panelRect = (RectTransform)_panel.transform;
            _panelRect.anchorMin = _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRect.pivot = new Vector2(0.5f, 0.5f);
            _panelRect.sizeDelta = _explainSize;

            // Текст на всю табличку над кнопкой, кнопка — внизу по центру.
            var textRect = _text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(_explainPadding, _explainButtonRoom);
            textRect.offsetMax = new Vector2(-_explainPadding, -_explainPadding);
            _text.alignment = TextAlignmentOptions.Center;
            _text.enableAutoSizing = true;
            _text.fontSizeMin = _explainFont.x;
            _text.fontSizeMax = _explainFont.y;

            var okRect = (RectTransform)_ok.transform;
            okRect.anchorMin = okRect.anchorMax = new Vector2(0.5f, 0f);
            okRect.pivot = new Vector2(0.5f, 0f);
            okRect.anchoredPosition = new Vector2(0f, _explainPadding * 0.75f);

            if (_explainPop > 0f)
            {
                _panelRect.localScale = Vector3.one * 0.6f;
                DG.Tweening.DOTween.To(() => _panelRect.localScale.x, v => _panelRect.localScale = new Vector3(v, v, 1f), 1f, _explainPop)
                    .SetEase(DG.Tweening.Ease.OutBack).SetLink(gameObject);
            }
        }

        /// <summary>
        /// Табличка объяснения рядом с целью: справа или слева (где просторнее), иначе снизу или сверху (над стрелкой),
        /// и не за краем экрана. Считается каждый кадр (цель может двигаться), без выделения памяти.
        /// </summary>
        private void PlaceExplain(Camera uiCamera, Vector2 screen, Vector2 half)
        {
            var root = (RectTransform)_panelRect.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out var center))
                return;

            var area = root.rect;
            var h = half / _canvas.scaleFactor;
            var size = _explainSize * 0.5f;
            var pointerRoom = _pointer != null ? _pointer.rect.height + _explainGap : 0f;
            var right = area.xMax - (center.x + h.x);
            var left = center.x - h.x - area.xMin;
            var below = center.y - h.y - area.yMin;
            var above = area.yMax - (center.y + h.y + pointerRoom);
            var needX = size.x * 2f + _explainGap + _explainMargin;
            var needY = size.y * 2f + _explainGap + _explainMargin;

            Vector2 position;
            if (right >= needX && right >= left)
                position = new Vector2(center.x + h.x + _explainGap + size.x, center.y);
            else if (left >= needX)
                position = new Vector2(center.x - h.x - _explainGap - size.x, center.y);
            else if (right >= needX)
                position = new Vector2(center.x + h.x + _explainGap + size.x, center.y);
            else if (below >= needY)
                position = new Vector2(center.x, center.y - h.y - _explainGap - size.y);
            else if (above >= needY)
                position = new Vector2(center.x, center.y + h.y + pointerRoom + _explainGap + size.y);
            else
                position = new Vector2(center.x, below >= above ? area.yMin + _explainMargin + size.y : area.yMax - _explainMargin - size.y);

            position.x = Mathf.Clamp(position.x, area.xMin + _explainMargin + size.x, area.xMax - _explainMargin - size.x);
            position.y = Mathf.Clamp(position.y, area.yMin + _explainMargin + size.y, area.yMax - _explainMargin - size.y);
            _panelRect.localPosition = position;
        }

        /// <summary>Цель — элемент интерфейса или рамка вокруг двух соседних.</summary>
        public void PointAt(RectTransform target, RectTransform second = null)
        {
            _targetRect = target;
            _targetRectSecond = second;
            // Объяснение со стрелкой на кнопку (книга правил, «Играть», сундук): нажать можно и саму кнопку — подсказка
            // закрывается, кнопка делает своё (07.12: на шаге книги правил нажималось только «Понятно»).
            if (_keepText && target != null && target.TryGetComponent(out _targetButton))
                _targetButton.onClick.AddListener(RequestClose);
            ShowFocus();
        }

        /// <summary>Цель — точка стола с радиусом в метрах. Стрелка на ней; others — ещё круги того же радиуса, без стрелки.</summary>
        public void PointAt(Vector3 point, float radius, Camera camera, IReadOnlyList<Vector3> others = null)
        {
            _targetPoint = point;
            _targetRadius = radius;
            _area = false;
            _worldCamera = camera;
            _extraCount = others != null ? Mathf.Min(others.Count, MaxExtraCircles) : 0;
            for (var i = 0; i < _extraCount; i++)
                _extraPoints[i] = others[i];
            ShowFocus();
        }

        /// <summary>
        /// Цель — прямоугольник стола (весь лоток: «бросайте сюда», 07.12, предложение автора): центр и половины сторон в мире.
        /// Рамка по краям прямоугольника на экране, стрелка на верхний край. Нажатия не блокируются: игрок держит стакан
        /// и может отпустить его мимо — взять снова должно получиться.
        /// </summary>
        public void PointAtArea(Vector3 center, Vector3 halfX, Vector3 halfZ, Camera camera)
        {
            _targetPoint = center;
            _areaHalfX = halfX;
            _areaHalfZ = halfZ;
            _area = true;
            _worldCamera = camera;
            _extraCount = 0;
            ShowFocus();
        }

        private void ShowFocus()
        {
            _canvas = GetComponentInParent<Canvas>().rootCanvas;
            _hasTarget = true;
            if (_pointer != null)
                _pointer.gameObject.SetActive(true);
            if (_spotlight != null)
            {
                _spotlight.gameObject.SetActive(true);
                // Затемнение ловит нажатия мимо цели (дырки — в MoveFocus, там и включается).
                _spotlight.raycastTarget = false;
            }
            if (_panel != null && _caption != null && _caption.gameObject.activeSelf && !_keepText)
                _panel.SetActive(false);
            MoveFocus();
        }

        private void LateUpdate()
        {
            if (_hasTarget)
                MoveFocus();
        }

        private void MoveFocus()
        {
            var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (!TargetOnScreen(uiCamera, out var screen, out var half, out var corner))
            {
                // Цели нет на экране: не запирать игрока — нажатия проходят.
                if (_spotlight != null)
                    _spotlight.raycastTarget = false;
                return;
            }

            if (_keepText && _panelRect != null)
                PlaceExplain(uiCamera, screen, half);

            if (_spotlight != null)
                MoveSpotlight(uiCamera, screen, half, corner);
            if (_pointer != null)
                MovePointer(uiCamera, screen, half.y);
            UpdateHoles(screen, half);
        }

        /// <summary>
        /// Дырки в затемнении: цель (и круги остальных костей). У объяснения дырок нет — сначала «Понятно».
        /// </summary>
        private void UpdateHoles(Vector2 screen, Vector2 half)
        {
            if (_blocker == null || _spotlight == null)
                return;

            if (_area)
            {
                _spotlight.raycastTarget = false;
                return;
            }

            _spotlight.raycastTarget = true;
            _blocker.ClearHoles();
            if (_keepText)
            {
                // У объяснения проходит только «Понятно» и сама цель-кнопка.
                if (_targetButton != null)
                    _blocker.AddHole(screen, half, false);
                return;
            }

            var round = _targetRect == null;
            _blocker.AddHole(screen, half, round);
            if (!round || _worldCamera == null)
                return;

            for (var i = 0; i < _extraCount; i++)
                _blocker.AddHole(_worldCamera.WorldToScreenPoint(_extraPoints[i]), half, true);
        }

        /// <summary>Центр цели, половина размера и скругление в пикселях экрана.</summary>
        private bool TargetOnScreen(Camera uiCamera, out Vector2 screen, out Vector2 half, out float corner)
        {
            if (_targetRect != null)
            {
                var min = new Vector2(float.MaxValue, float.MaxValue);
                var max = new Vector2(float.MinValue, float.MinValue);
                Encapsulate(_targetRect, uiCamera, ref min, ref max);
                if (_targetRectSecond != null)
                    Encapsulate(_targetRectSecond, uiCamera, ref min, ref max);

                var padding = _rectPadding * _canvas.scaleFactor;
                screen = (min + max) * 0.5f;
                half = (max - min) * 0.5f + new Vector2(padding, padding);
                corner = _rectCorner * _canvas.scaleFactor;
                return true;
            }

            if (_area && _worldCamera != null)
            {
                AreaCorners[0] = _targetPoint - _areaHalfX - _areaHalfZ;
                AreaCorners[1] = _targetPoint + _areaHalfX - _areaHalfZ;
                AreaCorners[2] = _targetPoint + _areaHalfX + _areaHalfZ;
                AreaCorners[3] = _targetPoint - _areaHalfX + _areaHalfZ;
                var min = new Vector2(float.MaxValue, float.MaxValue);
                var max = new Vector2(float.MinValue, float.MinValue);
                for (var i = 0; i < AreaCorners.Length; i++)
                {
                    Vector2 point = _worldCamera.WorldToScreenPoint(AreaCorners[i]);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }

                var padding = _rectPadding * _canvas.scaleFactor;
                screen = (min + max) * 0.5f;
                half = (max - min) * 0.5f + new Vector2(padding, padding);
                corner = _rectCorner * _canvas.scaleFactor;
                return true;
            }

            if (_worldCamera != null)
            {
                screen = _worldCamera.WorldToScreenPoint(_targetPoint);
                Vector2 edge = _worldCamera.WorldToScreenPoint(_targetPoint + _worldCamera.transform.right * _targetRadius);
                var radius = Vector2.Distance(screen, edge) * _focusPadding;
                half = new Vector2(radius, radius);
                corner = radius;
                return true;
            }

            screen = default;
            half = default;
            corner = 0f;
            return false;
        }

        private static void Encapsulate(RectTransform rect, Camera uiCamera, ref Vector2 min, ref Vector2 max)
        {
            rect.GetWorldCorners(Corners);
            for (var i = 0; i < Corners.Length; i++)
            {
                var point = RectTransformUtility.WorldToScreenPoint(uiCamera, Corners[i]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        private void MoveSpotlight(Camera uiCamera, Vector2 screen, Vector2 half, float corner)
        {
            var rectTransform = _spotlight.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, uiCamera, out var local))
                return;

            var rect = rectTransform.rect;
            var toHeight = 1f / _canvas.scaleFactor / rect.height;
            _material.SetVector(CenterId, new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height));
            _material.SetVector(HalfSizeId, half * toHeight);
            _material.SetFloat(CornerId, corner * toHeight);
            _material.SetFloat(AspectId, rect.width / rect.height);

            for (var i = 0; i < _extraCount; i++)
            {
                Vector2 extra = _worldCamera.WorldToScreenPoint(_extraPoints[i]);
                Vector2 edge = _worldCamera.WorldToScreenPoint(_extraPoints[i] + _worldCamera.transform.right * _targetRadius);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, extra, uiCamera, out var extraLocal);
                _extraCircles[i] = new Vector4((extraLocal.x - rect.xMin) / rect.width, (extraLocal.y - rect.yMin) / rect.height,
                    Vector2.Distance(extra, edge) * _focusPadding * toHeight, 0f);
            }

            _material.SetFloat(ExtraCountId, _extraCount);
            if (_extraCount > 0)
                _material.SetVectorArray(ExtraCirclesId, _extraCircles);
        }

        /// <summary>Стрелка острием на верхний край рамки, надпись над ней, но не за краем экрана.</summary>
        private void MovePointer(Camera uiCamera, Vector2 screen, float halfHeight)
        {
            var parent = (RectTransform)_pointer.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen + Vector2.up * halfHeight, uiCamera, out var local))
                return;

            // Цель у верхнего края: стрелка заходит на круг, зато надпись остаётся на экране.
            local.y = Mathf.Min(local.y, parent.rect.yMax - _pointer.rect.height - CaptionRoom);
            _pointer.localPosition = local;
            if (_caption == null)
                return;

            var captionRect = _caption.rectTransform;
            var room = Mathf.Max(0f, parent.rect.width - captionRect.rect.width) * 0.5f;
            var position = captionRect.anchoredPosition;
            position.x = Mathf.Clamp(local.x, parent.rect.center.x - room, parent.rect.center.x + room) - local.x;
            captionRect.anchoredPosition = position;
            FitCaptionPlate();
        }
    }
}
