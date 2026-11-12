using System;
using System.Collections.Generic;
using System.Threading;
using Base.Platform;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using Zenject;
using Zonk.Configs;
using Zonk.Progress;
using Zonk.UI.Views;

namespace Zonk.UI.Windows
{
    /// <summary>
    /// Рекорды: вкладка на каждую таблицу (LeaderboardConfig), лучшие игроки и место игрока. Данные — площадки
    /// (ILeaderboardService); свой результат отправляет PlayerStats после партий. Закрытие — кнопка «Назад».
    /// </summary>
    public sealed class LeaderboardWindow : UiWindow
    {
        private const int TopCount = 10;

        [SerializeField] private TMP_Text _title;
        [SerializeField] private RectTransform _tabs;
        [SerializeField] private UiButtonView _tabTemplate;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private RectTransform _list;
        [SerializeField] private TMP_Text _rowTemplate;

        [Tooltip("Префаб строки (Prefabs/UI/Parts/LeaderboardRow). Пусто — старый текстовый шаблон _rowTemplate")]
        [SerializeField] private LeaderboardRowView _rowPrefab;
        [SerializeField] private TMP_Text _me;
        [SerializeField] private UiButtonView _back;

        [Tooltip("«Войти, чтобы попасть в таблицу»: видна анониму там, где таблицы есть (Яндекс). Пусто — кнопки нет")]
        [SerializeField] private UiButtonView _login;

        protected override UiButtonView BackButton => _back;


        private readonly List<UiButtonView> _tabButtons = new List<UiButtonView>();
        private readonly List<GameObject> _rows = new List<GameObject>();
        private ContentDatabase _content;
        private ILeaderboardService _leaderboards;
        private PlayerStats _stats;
        private List<LeaderboardConfig> _boards;
        private LeaderboardConfig _shown;
        private CancellationTokenSource _loadCts;
        private IPlatformService _platform;
        private bool _loggingIn;

#if UNITY_EDITOR
        public void EditorSetupLogin(UiButtonView login)
        {
            _login = login;
        }

        public void EditorSetup(TMP_Text title, RectTransform tabs, UiButtonView tabTemplate, TMP_Text status, RectTransform list,
            TMP_Text rowTemplate, TMP_Text me, UiButtonView back, LeaderboardRowView rowPrefab)
        {
            _rowPrefab = rowPrefab;
            _title = title;
            _tabs = tabs;
            _tabTemplate = tabTemplate;
            _status = status;
            _list = list;
            _rowTemplate = rowTemplate;
            _me = me;
            _back = back;
        }
#endif

        [Inject]
        public void Construct(ContentDatabase content, ILeaderboardService leaderboards, PlayerStats stats,
            [InjectOptional] IPlatformService platform)
        {
            _platform = platform;
            _content = content;
            _leaderboards = leaderboards;
            _stats = stats;
        }

        private void Awake()
        {
            _tabTemplate.gameObject.SetActive(false);
            UiPress.UseSound(_tabTemplate, Zonk.Presentation.Sfx.Tab);
            if (_rowTemplate != null)
                _rowTemplate.gameObject.SetActive(false);
            _back.OnClick(RequestClose);
            if (_login != null)
                _login.OnClick(() => LoginAsync(this.GetCancellationTokenOnDestroy()).Forget());
        }

        /// <summary>Аноним видит таблицу, но записывать в неё может только вошедший игрок (Яндекс): предложить вход.</summary>
        private bool NeedsLogin => _platform != null && _leaderboards != null && _leaderboards.IsAvailable && !_platform.IsAuthorized;

        private void RefreshLogin()
        {
            if (_login == null)
                return;

            _login.gameObject.SetActive(NeedsLogin);
            _login.SetText(T("leaderboard.login"));
            _login.Interactable = !_loggingIn;
        }

        /// <summary>Вход в аккаунт площадки: после входа результаты из очереди уходят в таблицы, таблица перечитывается.</summary>
        private async UniTaskVoid LoginAsync(CancellationToken ct)
        {
            if (_loggingIn || _platform == null)
                return;

            _loggingIn = true;
            RefreshLogin();
            try
            {
                if (!await _platform.AuthorizeAsync(ct))
                    return;

                await _stats.SubmitAsync(ct);
                if (_shown != null)
                    Show(_shown);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _loggingIn = false;
                if (this != null)
                    RefreshLogin();
            }
        }

        private void OnDestroy()
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
        }

        protected override void OnShowing()
        {
            _title.text = T("leaderboard.title");
            _back.SetText(T("ui.back"));
            RefreshLogin();

            _boards = _content.All<LeaderboardConfig>();
            _boards.Sort((a, b) => a.Order.CompareTo(b.Order));
            foreach (var board in _boards)
            {
                var captured = board;
                var tab = _tabTemplate.Spawn(_tabs);
                tab.SetText(T(board.NameKey));
                tab.OnClick(() => Show(captured));
                _tabButtons.Add(tab);
            }

            // Свежий результат — до чтения таблицы.
            _stats.SubmitAsync(this.GetCancellationTokenOnDestroy()).Forget();

            if (_boards.Count > 0)
                Show(_boards[0]);
            else
                _status.text = T("leaderboard.unavailable");
        }

        private void Show(LeaderboardConfig board)
        {
            _shown = board;
            for (var i = 0; i < _tabButtons.Count; i++)
                _tabButtons[i].SetColor(_boards[i] == board ? UiColors.ButtonAccent : UiColors.ButtonMuted);

            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
            LoadAsync(board, _loadCts.Token).Forget();
        }

        private async UniTaskVoid LoadAsync(LeaderboardConfig board, CancellationToken ct)
        {
            foreach (var row in _rows)
                Destroy(row);
            _rows.Clear();
            _me.text = T("leaderboard.mine", _stats.Value(board.Metric));

            if (!_leaderboards.IsAvailable)
            {
                _status.text = T("leaderboard.unavailable");
                return;
            }

            _status.text = T("leaderboard.loading");
            IReadOnlyList<LeaderboardEntry> top;
            LeaderboardEntry mine;
            try
            {
                top = await _leaderboards.GetTopAsync(board.TechnicalName, TopCount, ct);
                mine = await _leaderboards.GetPlayerEntryAsync(board.TechnicalName, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Leaderboard] {board.TechnicalName}: {e.Message}");
                if (this != null)
                    _status.text = T("leaderboard.unavailable");
                return;
            }

            if (this == null)
                return;

            _status.text = top == null || top.Count == 0 ? T("leaderboard.empty") : string.Empty;
            if (top != null)
            {
                foreach (var entry in top)
                {
                    var playerName = string.IsNullOrEmpty(entry.PlayerName) ? T("leaderboard.anonymous") : entry.PlayerName;
                    if (_rowPrefab != null)
                    {
                        var view = Instantiate(_rowPrefab, _list);
                        view.gameObject.SetActive(true);
                        view.Setup(entry.Rank, playerName, entry.Score, entry.IsCurrentPlayer);
                        _rows.Add(view.gameObject);
                        continue;
                    }

                    var row = Instantiate(_rowTemplate, _list);
                    row.gameObject.SetActive(true);
                    row.text = T("leaderboard.row", entry.Rank, playerName, entry.Score);
                    row.color = entry.IsCurrentPlayer ? UiColors.Gold : UiColors.Text;
                    _rows.Add(row.gameObject);
                }
            }

            if (mine != null)
                _me.text = T("leaderboard.myRank", mine.Rank, mine.Score);
        }
    }
}
