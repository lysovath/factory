using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Factory.UI
{
    [Serializable]
    public class PlacedBuildingRecord
    {
        public string definitionId;
        public int cellX;
        public int cellY;
        public int facingIndex;
        public int level = 1;
    }

    [Serializable]
    public class AccountSaveData
    {
        public string accountId;
        public string displayName;
        public long balanceRiel = 10000;
        public float playtimeSeconds = 0f;
        public long totalEarnedRiel = 0;
        public int totalOreSold = 0;
        public int totalPlatesSold = 0;
        public int milestoneTier = 0;
        public string lastSavedUtc;
        public List<PlacedBuildingRecord> buildings = new List<PlacedBuildingRecord>();
    }

    [Serializable]
    public class AccountSummary
    {
        public string accountId;
        public string displayName;
        public long balanceRiel;
        public int machineCount;
    }

    [Serializable]
    public class AccountIndexData
    {
        public string activeAccountId;
        public List<AccountSummary> accounts = new List<AccountSummary>();
    }

    /// <summary>
    /// Local JSON continuous-play account &amp; factory persistence stored in Application.persistentDataPath.
    /// Keeps player save data completely out of the Unity Assets folder (zero Git clutter).
    /// </summary>
    public static class UIAccountSaveManager
    {
        private const string SaveFolderName = "FactorySaves";
        private const string IndexFileName = "accounts_index.json";

        private static AccountIndexData _index;
        private static AccountSaveData _activeSave;

        public static string ActiveAccountId => _activeSave != null ? _activeSave.accountId : "player_1";
        public static string ActiveAccountName => _activeSave != null ? _activeSave.displayName : "Player 1";

        private static string SaveDir => Path.Combine(Application.persistentDataPath, SaveFolderName);
        private static string IndexPath => Path.Combine(SaveDir, IndexFileName);

        private static string GetAccountFilePath(string accountId) =>
            Path.Combine(SaveDir, $"account_{SanitizeId(accountId)}.json");

        public static AccountSaveData EnsureLoaded()
        {
            if (_index == null) LoadIndex();

            if (_index.accounts.Count == 0)
            {
                var def = new AccountSaveData
                {
                    accountId = "player_1",
                    displayName = "Player 1",
                    balanceRiel = 10000,
                    playtimeSeconds = 0f,
                    lastSavedUtc = DateTime.UtcNow.ToString("o")
                };
                _index.activeAccountId = def.accountId;
                _index.accounts.Add(new AccountSummary
                {
                    accountId = def.accountId,
                    displayName = def.displayName,
                    balanceRiel = def.balanceRiel,
                    machineCount = 0
                });
                _activeSave = def;
                WriteAccountFile(def);
                WriteIndex();
                return _activeSave;
            }

            if (string.IsNullOrEmpty(_index.activeAccountId))
                _index.activeAccountId = _index.accounts[0].accountId;

            if (_activeSave == null || _activeSave.accountId != _index.activeAccountId)
            {
                _activeSave = ReadAccountFile(_index.activeAccountId) ?? new AccountSaveData
                {
                    accountId = _index.activeAccountId,
                    displayName = FindSummary(_index.activeAccountId)?.displayName ?? "Player 1",
                    balanceRiel = 10000
                };
            }

            return _activeSave;
        }

        public static List<AccountSummary> GetAllAccounts()
        {
            EnsureLoaded();
            return new List<AccountSummary>(_index.accounts);
        }

        public static AccountSaveData CreateNewAccount(string rawName)
        {
            EnsureLoaded();

            string trimmed = string.IsNullOrWhiteSpace(rawName)
                ? $"Player {_index.accounts.Count + 1}"
                : rawName.Trim();
            if (trimmed.Length > 20) trimmed = trimmed.Substring(0, 20);

            string id = $"acc_{DateTime.UtcNow:yyyyMMddHHmmss}_{_index.accounts.Count + 1}";
            var save = new AccountSaveData
            {
                accountId = id,
                displayName = trimmed,
                balanceRiel = 10000,
                playtimeSeconds = 0f,
                lastSavedUtc = DateTime.UtcNow.ToString("o")
            };

            _index.accounts.Add(new AccountSummary
            {
                accountId = save.accountId,
                displayName = save.displayName,
                balanceRiel = save.balanceRiel,
                machineCount = 0
            });
            _index.activeAccountId = save.accountId;
            _activeSave = save;

            WriteAccountFile(save);
            WriteIndex();
            return save;
        }

        public static AccountSaveData SwitchAccount(string accountId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(accountId)) return _activeSave;

            AccountSummary summary = FindSummary(accountId);
            if (summary == null) return _activeSave;

            _index.activeAccountId = accountId;
            _activeSave = ReadAccountFile(accountId) ?? new AccountSaveData
            {
                accountId = accountId,
                displayName = summary.displayName,
                balanceRiel = summary.balanceRiel > 0 ? summary.balanceRiel : 10000
            };

            WriteIndex();
            return _activeSave;
        }

        public static void SaveCurrentState(
            long balanceRiel,
            float playtimeSeconds,
            List<PlacedBuildingRecord> buildings,
            long totalEarnedRiel = 0,
            int totalOreSold = 0,
            int totalPlatesSold = 0,
            int milestoneTier = 0)
        {
            EnsureLoaded();
            if (_activeSave == null) return;

            _activeSave.balanceRiel = balanceRiel;
            _activeSave.playtimeSeconds = playtimeSeconds;
            _activeSave.totalEarnedRiel = totalEarnedRiel;
            _activeSave.totalOreSold = totalOreSold;
            _activeSave.totalPlatesSold = totalPlatesSold;
            _activeSave.milestoneTier = milestoneTier;
            _activeSave.lastSavedUtc = DateTime.UtcNow.ToString("o");
            _activeSave.buildings = buildings ?? new List<PlacedBuildingRecord>();

            AccountSummary summary = FindSummary(_activeSave.accountId);
            if (summary != null)
            {
                summary.balanceRiel = balanceRiel;
                summary.machineCount = _activeSave.buildings.Count;
            }

            WriteAccountFile(_activeSave);
            WriteIndex();
        }

        private static AccountSummary FindSummary(string accountId)
        {
            if (_index == null) return null;
            for (int i = 0; i < _index.accounts.Count; i++)
            {
                if (_index.accounts[i].accountId == accountId) return _index.accounts[i];
            }
            return null;
        }

        private static void LoadIndex()
        {
            try
            {
                if (File.Exists(IndexPath))
                {
                    string json = File.ReadAllText(IndexPath);
                    _index = JsonUtility.FromJson<AccountIndexData>(json);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UI] Failed to read account index: {ex.Message}");
            }

            if (_index == null) _index = new AccountIndexData();
            if (_index.accounts == null) _index.accounts = new List<AccountSummary>();
        }

        private static void WriteIndex()
        {
            try
            {
                Directory.CreateDirectory(SaveDir);
                File.WriteAllText(IndexPath, JsonUtility.ToJson(_index, prettyPrint: true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UI] Failed to save account index: {ex.Message}");
            }
        }

        private static AccountSaveData ReadAccountFile(string accountId)
        {
            try
            {
                string path = GetAccountFilePath(accountId);
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path);
                return JsonUtility.FromJson<AccountSaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UI] Failed to load account '{accountId}': {ex.Message}");
                return null;
            }
        }

        private static void WriteAccountFile(AccountSaveData data)
        {
            try
            {
                Directory.CreateDirectory(SaveDir);
                File.WriteAllText(GetAccountFilePath(data.accountId), JsonUtility.ToJson(data, prettyPrint: true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UI] Failed to save account '{data.accountId}': {ex.Message}");
            }
        }

        private static string SanitizeId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "default";
            foreach (char c in Path.GetInvalidFileNameChars())
                id = id.Replace(c, '_');
            return id;
        }
    }
}
