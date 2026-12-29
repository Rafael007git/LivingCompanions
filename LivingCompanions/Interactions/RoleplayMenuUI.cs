using System.Collections.Generic;
using HarmonyLib;
using FurnitureAnimations;
using LivingCompanions.CastleLife;
using LivingCompanions.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LivingCompanions.Interactions
{
    public class RoleplayMenuUI : MonoBehaviour
    {
        public static RoleplayMenuUI Instance { get; private set; }
        public static bool IsChoosingCallCompanion { get; private set; }

        private readonly List<GameObject> _nativeCombatButtons = new List<GameObject>();
        private readonly List<GameObject> _castleRoleplayButtons = new List<GameObject>();
        private bool _panelCommandsInitialized;
        private GameObject _cachedPanelCommands;

        private CharacterCustomization _targetCompanion;

        private Transform _carryBtnTrans;
        private Text _carryBtnText;

        private Transform _followBtnTrans;
        private Text _followBtnText;

        private Transform _callBtnTrans;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            if (IsChoosingCallCompanion && (Global.code == null || Global.code.uiChooseCompanion == null || !Global.code.uiChooseCompanion.gameObject.activeInHierarchy))
            {
                IsChoosingCallCompanion = false;
            }

            // Поддерживаем актуальность кнопок, пока удержана R в замке
            if (Global.code != null && Global.code.uiCombat != null && Global.code.uiCombat.panelCommands != null &&
                Global.code.uiCombat.panelCommands.activeSelf && IsInCastle())
            {
                RefreshButtonsVisibility();
            }
        }

        public static bool IsInCastle()
        {
            return Global.code != null &&
                   Global.code.curlocation != null &&
                   Global.code.curlocation.locationType == LocationType.home;
        }

        public void OnCastleCommandMenuOpened()
        {
            if (Global.code == null || Global.code.uiCombat == null || Global.code.uiCombat.panelCommands == null)
                return;

            if (IsChoosingCallCompanion)
            {
                CancelCallChooser();
                return;
            }

            _targetCompanion = CarryManager.IsCarrying ? null : FindNearestVisibleCompanion(ModConfig.GrabDistance.Value);
            bool canCallAnyone = FollowManager.HasAnyCallableCompanion();

            if (!CarryManager.IsCarrying && _targetCompanion == null && !canCallAnyone)
                return;

            GameObject panelCommands = Global.code.uiCombat.panelCommands;
            EnsurePanelCommandsBuilt(panelCommands);
            SetCastleMode(true);
            RefreshButtonsVisibility();

            panelCommands.SetActive(true);
        }

        public void OnCombatCommandMenuOpened()
        {
            if (!_panelCommandsInitialized || _cachedPanelCommands == null) return;
            SetCastleMode(false);
        }

        private void EnsurePanelCommandsBuilt(GameObject panelCommands)
        {
            if (_panelCommandsInitialized && _cachedPanelCommands == panelCommands && _carryBtnTrans != null)
                return;

            _panelCommandsInitialized = false;
            _cachedPanelCommands = panelCommands;

            _nativeCombatButtons.Clear();
            Transform templateBtn = null;

            // Ищем кнопки по всей вложенности panelCommands, а не только среди прямых детей
            Button[] allButtons = panelCommands.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < allButtons.Length; i++)
            {
                Button btn = allButtons[i];
                if (btn == null) continue;

                _nativeCombatButtons.Add(btn.gameObject);
                if (templateBtn == null)
                    templateBtn = btn.transform;
            }

            if (templateBtn == null)
            {
                LivingCompanionsPlugin.Log.LogError("[RoleplayMenuUI] No Button found inside panelCommands!");
                return;
            }

            Transform container = templateBtn.parent;

            // 1. CARRY / PUT DOWN
            _carryBtnTrans = Instantiate(templateBtn, container);
            _carryBtnTrans.name = "LC_CarryBtn";
            _carryBtnText = _carryBtnTrans.GetComponentInChildren<Text>();
            SetupOptionButton(_carryBtnTrans, "CARRY", () =>
            {
                CharacterCustomization target = _targetCompanion;
                CloseCommandPanel();

                if (CarryManager.IsCarrying)
                {
                    CarryManager.Instance.StopCarry();
                    return;
                }

                if (target != null)
                {
                    Companion comp = target.GetComponent<Companion>();
                    if (comp != null)
                    {
                        FollowManager.StopFollowing(comp);
                    }
                    CarryManager.Instance.StartCarry(target);
                }
            });

            // 2. FOLLOW ME / STOP FOLLOW
            _followBtnTrans = Instantiate(templateBtn, container);
            _followBtnTrans.name = "LC_FollowBtn";
            _followBtnText = _followBtnTrans.GetComponentInChildren<Text>();
            SetupOptionButton(_followBtnTrans, "FOLLOW ME", () =>
            {
                CharacterCustomization target = _targetCompanion;
                CloseCommandPanel();

                if (target != null)
                {
                    Companion comp = target.GetComponent<Companion>();
                    if (comp != null)
                    {
                        FollowManager.ToggleFollow(comp);
                    }
                }
            });

            // 3. CALL (открывает нативное окно uiChooseCompanion с портретами)
            _callBtnTrans = Instantiate(templateBtn, container);
            _callBtnTrans.name = "LC_CallBtn";
            SetupOptionButton(_callBtnTrans, "CALL", () =>
            {
                CloseCommandPanel();
                OpenCallChooser();
            });

            _castleRoleplayButtons.Clear();
            _castleRoleplayButtons.Add(_carryBtnTrans.gameObject);
            _castleRoleplayButtons.Add(_followBtnTrans.gameObject);
            _castleRoleplayButtons.Add(_callBtnTrans.gameObject);

            // Если у контейнера нет LayoutGroup, расставляем кнопки по координатам штатных
            if (container.GetComponent<LayoutGroup>() == null && _nativeCombatButtons.Count > 0)
            {
                RectTransform firstRect = _nativeCombatButtons[0].GetComponent<RectTransform>();
                float stepY = 46f;
                if (_nativeCombatButtons.Count >= 2)
                {
                    RectTransform secondRect = _nativeCombatButtons[1].GetComponent<RectTransform>();
                    float diff = Mathf.Abs(firstRect.anchoredPosition.y - secondRect.anchoredPosition.y);
                    if (diff > 10f) stepY = diff;
                }

                for (int i = 0; i < _castleRoleplayButtons.Count; i++)
                {
                    RectTransform rt = _castleRoleplayButtons[i].GetComponent<RectTransform>();
                    if (rt != null && firstRect != null)
                    {
                        rt.anchoredPosition = new Vector2(firstRect.anchoredPosition.x, firstRect.anchoredPosition.y - stepY * i);
                    }
                }
            }

            _panelCommandsInitialized = true;
            SetCastleMode(false);
        }

        private void SetCastleMode(bool castleMode)
        {
            for (int i = 0; i < _nativeCombatButtons.Count; i++)
            {
                if (_nativeCombatButtons[i] != null)
                    _nativeCombatButtons[i].SetActive(!castleMode);
            }

            for (int i = 0; i < _castleRoleplayButtons.Count; i++)
            {
                if (_castleRoleplayButtons[i] != null)
                    _castleRoleplayButtons[i].SetActive(castleMode);
            }
        }

        private void RefreshButtonsVisibility()
        {
            if (!_panelCommandsInitialized) return;

            if (CarryManager.IsCarrying)
            {
                if (_carryBtnTrans != null) _carryBtnTrans.gameObject.SetActive(true);
                if (_carryBtnText != null) _carryBtnText.text = "PUT DOWN";
                if (_followBtnTrans != null) _followBtnTrans.gameObject.SetActive(false);
                if (_callBtnTrans != null) _callBtnTrans.gameObject.SetActive(false);
                return;
            }

            Companion comp = _targetCompanion != null ? _targetCompanion.GetComponent<Companion>() : null;

            // 1. CARRY — только если рядом в кадре есть целевая компаньонка
            if (_carryBtnTrans != null)
            {
                _carryBtnTrans.gameObject.SetActive(_targetCompanion != null);
                if (_carryBtnText != null)
                    _carryBtnText.text = "CARRY";
            }

            // 2. FOLLOW ME / STOP FOLLOW — только если рядом есть свободная целевая компаньонка
            if (_followBtnTrans != null)
            {
                bool canFollow = comp != null && FollowManager.CanFollow(comp);
                _followBtnTrans.gameObject.SetActive(canFollow);

                if (canFollow && _followBtnText != null)
                {
                    _followBtnText.text = FollowManager.IsFollowing(comp) ? "STOP FOLLOW" : "FOLLOW ME";
                }
            }

            // 3. CALL — всегда, если есть хоть одна доступная для вызова компаньонка
            if (_callBtnTrans != null)
            {
                _callBtnTrans.gameObject.SetActive(FollowManager.HasAnyCallableCompanion());
            }
        }

        private void CloseCommandPanel()
        {
            if (Global.code != null && Global.code.uiCombat != null && Global.code.uiCombat.panelCommands != null)
            {
                Global.code.uiCombat.panelCommands.SetActive(false);
            }
            _targetCompanion = null;
        }

        private void OpenCallChooser()
        {
            if (Global.code == null || Global.code.uiChooseCompanion == null)
            {
                LivingCompanionsPlugin.Log.LogError("[RoleplayMenuUI] Global.code.uiChooseCompanion is unavailable!");
                return;
            }

            var chooser = Global.code.uiChooseCompanion;
            IsChoosingCallCompanion = true;

            if (chooser.iconHolderSelectionPanel != null && chooser.iconHolderSelectionPanel.parent != null)
            {
                chooser.iconHolderSelectionPanel.parent.gameObject.SetActive(true);
            }

            if (chooser.txtNoAvailable != null)
            {
                chooser.txtNoAvailable.text = "";
            }

            for (int i = chooser.iconHolderSelectionPanel.childCount - 1; i >= 0; i--)
            {
                Destroy(chooser.iconHolderSelectionPanel.GetChild(i).gameObject);
            }

            if (Global.code.companions != null && Global.code.companions.items != null)
            {
                for (int i = 0; i < Global.code.companions.items.Count; i++)
                {
                    Transform unit = Global.code.companions.items[i];
                    if (unit == null) continue;

                    Companion comp = unit.GetComponent<Companion>();
                    if (comp == null || !FollowManager.CanCall(comp))
                        continue;

                    Transform iconTrans = Instantiate(chooser.iconPrefab);
                    iconTrans.SetParent(chooser.iconHolderSelectionPanel, false);
                    iconTrans.localScale = Vector3.one;

                    CompanionSelectionIcon icon = iconTrans.GetComponent<CompanionSelectionIcon>();
                    if (icon != null)
                    {
                        icon.Initiate(unit, true);
                    }

                    Button btn = iconTrans.GetComponentInChildren<Button>();
                    if (btn != null)
                    {
                        for (int p = 0; p < btn.onClick.GetPersistentEventCount(); p++)
                        {
                            btn.onClick.SetPersistentListenerState(p, UnityEngine.Events.UnityEventCallState.Off);
                        }
                        btn.onClick.RemoveAllListeners();

                        Companion targetComp = comp;
                        btn.onClick.AddListener(() =>
                        {
                            CancelCallChooser();
                            if (RM.code != null && RM.code.sndSelectCompanion != null)
                            {
                                RM.code.PlayOneShot(RM.code.sndSelectCompanion);
                            }
                            FollowManager.CallCompanion(targetComp);
                        });
                    }
                }
            }

            chooser.gameObject.SetActive(true);
            Global.code.onGUI = true;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private static void CancelCallChooser()
        {
            IsChoosingCallCompanion = false;
            if (Global.code != null && Global.code.uiChooseCompanion != null)
            {
                Global.code.uiChooseCompanion.Close();
            }
        }

        private void SetupOptionButton(Transform btnTransform, string label, UnityEngine.Events.UnityAction onClickAction)
        {
            btnTransform.gameObject.SetActive(true);

            LocalizationText locText = btnTransform.GetComponentInChildren<LocalizationText>();
            if (locText != null)
            {
                locText.enabled = false;
            }

            Text txt = btnTransform.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.text = label;
            }

            Button btn = btnTransform.GetComponent<Button>();
            if (btn != null)
            {
                for (int i = 0; i < btn.onClick.GetPersistentEventCount(); i++)
                {
                    btn.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
                }
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(onClickAction);
            }
        }

        private CharacterCustomization FindNearestVisibleCompanion(float maxDistance)
        {
            Camera cam = Camera.main;
            if (cam == null || Player.code == null)
                return null;

            Vector3 playerPos = Player.code.transform.position;
            CharacterCustomization bestTarget = null;
            float bestScore = float.MaxValue;

            foreach (var comp in FindObjectsOfType<Companion>())
            {
                if (comp == null || !comp.gameObject.activeInHierarchy)
                    continue;

                CharacterCustomization cc = comp.GetComponent<CharacterCustomization>();
                if (cc == null || cc.interactingObject != null || LoveKinematicBridge.IsFurnitureLocked(cc))
                    continue;

                Vector3 targetPos = cc.transform.position + Vector3.up * 1.2f;
                float dist = Vector3.Distance(playerPos, cc.transform.position);
                if (dist > maxDistance)
                    continue;

                Vector3 vp = cam.WorldToViewportPoint(targetPos);
                if (vp.z <= 0f || vp.x < 0.15f || vp.x > 0.85f || vp.y < 0.1f || vp.y > 0.9f)
                    continue;

                float centerOffset = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
                float score = dist + centerOffset * 2.0f;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = cc;
                }
            }

            return bestTarget;
        }
    }

    [HarmonyPatch(typeof(Global), "HandleKeys")]
    public static class GlobalCommandMenuCastlePatch
    {
        [HarmonyPostfix]
        public static void Postfix(Global __instance)
        {
            if (__instance == null || __instance.uiCombat == null || __instance.uiCombat.panelCommands == null)
                return;

            if (PMC_Input.CommandingDown)
            {
                if (RoleplayMenuUI.IsInCastle())
                {
                    RoleplayMenuUI.Instance?.OnCastleCommandMenuOpened();
                }
                else
                {
                    RoleplayMenuUI.Instance?.OnCombatCommandMenuOpened();
                }
            }
        }
    }
}

