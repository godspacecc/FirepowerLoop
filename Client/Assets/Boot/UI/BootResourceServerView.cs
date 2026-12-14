using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Boot.UI
{
    /// <summary>
    /// APK 自带的资源服务器编辑界面，显示地址草稿并向配置存储和 Launcher 提交意图；
    /// 不连接服务器、不切换资源清单，也不依赖热更程序集或游戏 UI 框架。
    /// </summary>
    public sealed class BootResourceServerView : MonoBehaviour
    {
        [SerializeField] private Launcher _launcher;
        [SerializeField] private Button _entryButton;
        [SerializeField] private GameObject _editorPanel;
        [SerializeField] private Text _currentAddressText;
        [SerializeField] private InputField _addressInput;
        [SerializeField] private Text _feedbackText;
        [SerializeField] private Button _saveButton;
        [SerializeField] private Button _resetButton;
        [SerializeField] private Button _cancelButton;

        private bool _initialized;
        private bool _opened;
        /// <summary>失败页资源服务器入口的文字，用于显示当前启动语言。</summary>
        private Text _entryButtonLabel;
        /// <summary>资源服务器编辑面板的标题与输入提示。</summary>
        private Text _headingText;
        private Text _placeholderText;
        /// <summary>资源服务器编辑面板三个操作按钮的文字。</summary>
        private Text _saveButtonLabel;
        private Text _resetButtonLabel;
        private Text _cancelButtonLabel;
        /// <summary>界面请求代次；关闭、销毁或重新打开后，异步读取不得回写旧界面。</summary>
        private int _generation;

#if UNITY_INCLUDE_TESTS
        public static string TestPersistenceRoot { get; set; }
        public static Func<UniTask<string>> TestDefaultAddress { get; set; }
        public static void ResetTestPorts() { TestPersistenceRoot = null; TestDefaultAddress = null; }
        public void InitializeForTests() => InitializeOnce();
#endif

        private void Awake() => InitializeOnce();

        private void InitializeOnce()
        {
            if (_initialized) return;
            Require(_launcher, nameof(_launcher));
            Require(_entryButton, nameof(_entryButton));
            Require(_editorPanel, nameof(_editorPanel));
            Require(_currentAddressText, nameof(_currentAddressText));
            Require(_addressInput, nameof(_addressInput));
            Require(_feedbackText, nameof(_feedbackText));
            Require(_saveButton, nameof(_saveButton));
            Require(_resetButton, nameof(_resetButton));
            Require(_cancelButton, nameof(_cancelButton));
            _headingText = FindEditorText("Dialog/Heading");
            _placeholderText = _addressInput.placeholder as Text;
            _saveButtonLabel = _saveButton.GetComponentInChildren<Text>(true);
            _resetButtonLabel = _resetButton.GetComponentInChildren<Text>(true);
            _cancelButtonLabel = _cancelButton.GetComponentInChildren<Text>(true);
            Require(_headingText, nameof(_headingText));
            Require(_placeholderText, nameof(_placeholderText));
            Require(_saveButtonLabel, nameof(_saveButtonLabel));
            Require(_resetButtonLabel, nameof(_resetButtonLabel));
            Require(_cancelButtonLabel, nameof(_cancelButtonLabel));
            _headingText.text = BootTexts.BootResourceserverTitle;
            _placeholderText.text = BootTexts.BootResourceserverInputPlaceholder;
            _saveButtonLabel.text = BootTexts.BootResourceserverActionSaveandretry;
            _resetButtonLabel.text = BootTexts.BootResourceserverActionUsedefaultandretry;
            _cancelButtonLabel.text = BootTexts.BootResourceserverActionCancel;
            _entryButton.onClick.AddListener(OpenClicked);
            _saveButton.onClick.AddListener(SaveClicked);
            _resetButton.onClick.AddListener(ResetClicked);
            _cancelButton.onClick.AddListener(CancelClicked);
            _launcher.ResourceServerAvailabilityChanged += SetAvailability;
            _editorPanel.SetActive(false);
            SetAvailability(_launcher.CanEditResourceServer);
            _initialized = true;
        }

        private void OpenClicked() => OpenEditorAsync().Forget();
        private void ResetClicked() => RestoreDefaultAsync().Forget();
        private void CancelClicked() => CloseEditor(false);

        /// <summary>打开时读取真实覆盖地址或包内默认地址；读取失败仍保留手动输入和取消入口。</summary>
        public async UniTask OpenEditorAsync()
        {
            if (_opened || !_launcher.TryBeginResourceServerEdit()) return;
            _opened = true;
            int generation = ++_generation;
            _editorPanel.SetActive(true);
            _addressInput.text = string.Empty;
            _currentAddressText.text = BootTexts.BootResourceserverAddressReading;
            _feedbackText.text = BootTexts.BootResourceserverFeedbackReading;
            SetReading(true);
            try
            {
                string address = ResourceServerPreference.TryLoad(PersistenceRoot, out string saved, out _)
                    ? saved : await ReadDefaultAsync();
                if (!IsCurrent(generation)) return;
                _addressInput.text = address;
                _currentAddressText.text = BootTexts.BootResourceserverAddressValue(address);
                _feedbackText.text = BootTexts.BootResourceserverFeedbackEnteraddress;
            }
            catch (Exception)
            {
                if (!IsCurrent(generation)) return;
                _currentAddressText.text = BootTexts.BootResourceserverAddressUnavailable;
                _feedbackText.text = BootTexts.BootResourceserverFeedbackDefaultaddressreadfailed;
            }
            finally
            {
                if (IsCurrent(generation)) SetReading(false);
            }
        }

        /// <summary>完整校验并原子保存后才请求重启；无效输入或写入失败保留旧地址和编辑会话。</summary>
        private void SaveClicked()
        {
            if (!_opened || !_saveButton.interactable) return;
            if (!ResourceServerPreference.TrySave(_addressInput.text, PersistenceRoot, out _, out string diagnostic))
            {
                _feedbackText.text = diagnostic == "resource-server"
                    ? BootTexts.BootResourceserverFeedbackInvalidaddress
                    : BootTexts.BootResourceserverFeedbackSavefailed;
                return;
            }
            CloseEditor(true);
        }

        /// <summary>先确认包内默认值可用，再删除覆盖配置并重试；读取失败不删除上次有效地址。</summary>
        public async UniTask RestoreDefaultAsync()
        {
            if (!_opened || !_resetButton.interactable) return;
            int generation = _generation;
            SetReading(true);
            _feedbackText.text = BootTexts.BootResourceserverFeedbackRestoringdefault;
            try
            {
                string address = await ReadDefaultAsync();
                if (!IsCurrent(generation)) return;
                if (!ResourceServerPreference.TryNormalize(address, out _) ||
                    !ResourceServerPreference.TryReset(PersistenceRoot, out _))
                {
                    _feedbackText.text = BootTexts.BootResourceserverFeedbackRestoredefaultfailed;
                    return;
                }
                CloseEditor(true);
            }
            catch (Exception)
            {
                if (IsCurrent(generation))
                    _feedbackText.text = BootTexts.BootResourceserverFeedbackDefaultaddressreadfailedkept;
            }
            finally
            {
                if (IsCurrent(generation)) SetReading(false);
            }
        }

        private static async UniTask<string> ReadDefaultAsync()
        {
#if UNITY_INCLUDE_TESTS
            if (TestDefaultAddress != null) return await TestDefaultAddress();
#endif
            return (await BootstrapConfig.LoadDefaultAsync()).ResourceServer;
        }

        private static string PersistenceRoot
        {
            get
            {
#if UNITY_INCLUDE_TESTS
                if (TestPersistenceRoot != null) return TestPersistenceRoot;
#endif
                return Application.persistentDataPath;
            }
        }

        private bool IsCurrent(int generation) => this && _opened && generation == _generation;
        /// <summary>只有资源启动失败且可编辑时显示入口；正常加载、重试和纯离线模式隐藏。</summary>
        private void SetAvailability(bool available)
        {
            if (!_entryButtonLabel)
            {
                _entryButtonLabel = _entryButton.GetComponentInChildren<Text>(true);
            }
            if (_entryButtonLabel)
            {
                _entryButtonLabel.text = BootTexts.BootFailureActionResourceserver;
            }
            _entryButton.gameObject.SetActive(available && _launcher.ShouldShowResourceServer);
            _entryButton.interactable = available;
        }
        private void SetReading(bool reading)
        {
            _addressInput.interactable = !reading;
            _saveButton.interactable = !reading;
            _resetButton.interactable = !reading;
        }

        private void CloseEditor(bool restart)
        {
            if (!_opened) return;
            _opened = false;
            ++_generation;
            _addressInput.DeactivateInputField();
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                EventSystem.current.currentSelectedGameObject.transform.IsChildOf(_editorPanel.transform))
                EventSystem.current.SetSelectedGameObject(null);
            _editorPanel.SetActive(false);
            if (_launcher) _launcher.FinishResourceServerEdit(restart);
        }

        private void OnDisable() { if (_initialized) CloseEditor(false); }
        private void OnDestroy()
        {
            ++_generation;
            if (!_initialized) return;
            CloseEditor(false);
            if (_launcher) _launcher.ResourceServerAvailabilityChanged -= SetAvailability;
            _entryButton.onClick.RemoveListener(OpenClicked);
            _saveButton.onClick.RemoveListener(SaveClicked);
            _resetButton.onClick.RemoveListener(ResetClicked);
            _cancelButton.onClick.RemoveListener(CancelClicked);
        }

        /// <summary>按现有场景层级找到资源服务器面板中的文字组件。</summary>
        private Text FindEditorText(string path)
        {
            Transform target = _editorPanel.transform.Find(path);
            return target ? target.GetComponent<Text>() : null;
        }

        private void Require(UnityEngine.Object value, string field)
        {
            if (!value) throw new InvalidOperationException($"Boot 地址界面必需引用缺失：{name}.{field}");
        }
    }
}
