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
        public float playtimeSeconds;
        public long totalEarnedRiel;
        public int totalOreSold;
        public int totalPlatesSold;
        public int milestoneTier;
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

    // Saves and loads each player account's factory and Riel balance as local JSON files.
    public static class UIAccountSaveManager
    {
        private static AccountIndexData _index;
        private static AccountSaveData _activeSave;

        public static string ActiveAccountId => _activeSave != null ? _activeSave.accountId : "player_1";
        public static string ActiveAccountName => _activeSave != null ? _activeSave.displayName : "Player 1";

        private static string SaveDir => Path.Combine(Application.persistentDataPath, "FactorySaves");
        private static string IndexPath => Path.Combine(SaveDir, "accounts_index.json");

        private static string AccountPath(string id)
        {
            string safe = string.IsNullOrEmpty(id) ? "default" : id;
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
            return Path.Combine(SaveDir, $"account_{safe}.json");
        }

        public static AccountSaveData EnsureLoaded()
        {
            if (_index == null)
            {
                _index = ReadJson<AccountIndexData>(IndexPath) ?? new AccountIndexData();
                if (_index.accounts == null) _index.accounts = new List<AccountSummary>();
            }

            if (_index.accounts.Count == 0)
                return CreateAccountInternal("player_1", "Player 1");

            if (string.IsNullOrEmpty(_index.activeAccountId))
                _index.activeAccountId = _index.accounts[0].accountId;

            if (_activeSave == null || _activeSave.accountId != _index.activeAccountId)
            {
                AccountSummary sum = FindSummary(_index.activeAccountId);
                _activeSave = ReadJson<AccountSaveData>(AccountPath(_index.activeAccountId)) ?? new AccountSaveData
                {
                    accountId = _index.activeAccountId,
                    displayName = sum != null ? sum.displayName : "Player 1",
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
            string name = string.IsNullOrWhiteSpace(rawName) ? $"Player {_index.accounts.Count + 1}" : rawName.Trim();
            if (name.Length > 20) name = name.Substring(0, 20);
            string id = $"acc_{DateTime.UtcNow:yyyyMMddHHmmss}_{_index.accounts.Count + 1}";
            return CreateAccountInternal(id, name);
        }

        public static AccountSaveData SwitchAccount(string accountId)
        {
            EnsureLoaded();
            AccountSummary sum = FindSummary(accountId);
            if (sum == null) return _activeSave;

            _index.activeAccountId = accountId;
            _activeSave = ReadJson<AccountSaveData>(AccountPath(accountId)) ?? new AccountSaveData
            {
                accountId = accountId,
                displayName = sum.displayName,
                balanceRiel = sum.balanceRiel > 0 ? sum.balanceRiel : 10000
            };
            WriteJson(IndexPath, _index);
            return _activeSave;
        }

        public static void SaveCurrentState(
            long balanceRiel, float playtimeSeconds, List<PlacedBuildingRecord> buildings,
            long totalEarnedRiel = 0, int totalOreSold = 0, int totalPlatesSold = 0, int milestoneTier = 0)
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

            AccountSummary sum = FindSummary(_activeSave.accountId);
            if (sum != null)
            {
                sum.balanceRiel = balanceRiel;
                sum.machineCount = _activeSave.buildings.Count;
            }

            WriteJson(AccountPath(_activeSave.accountId), _activeSave);
            WriteJson(IndexPath, _index);
        }

        private static AccountSaveData CreateAccountInternal(string id, string name)
        {
            var save = new AccountSaveData { accountId = id, displayName = name, balanceRiel = 10000, lastSavedUtc = DateTime.UtcNow.ToString("o") };
            _index.accounts.Add(new AccountSummary { accountId = id, displayName = name, balanceRiel = 10000 });
            _index.activeAccountId = id;
            _activeSave = save;
            WriteJson(AccountPath(id), save);
            WriteJson(IndexPath, _index);
            return save;
        }

        private static AccountSummary FindSummary(string id)
        {
            if (_index == null) return null;
            for (int i = 0; i < _index.accounts.Count; i++)
                if (_index.accounts[i].accountId == id) return _index.accounts[i];
            return null;
        }

        private static T ReadJson<T>(string path) where T : class
        {
            try { return File.Exists(path) ? JsonUtility.FromJson<T>(File.ReadAllText(path)) : null; }
            catch (Exception ex) { Debug.LogWarning($"[UI] Failed reading {path}: {ex.Message}"); return null; }
        }

        private static void WriteJson(string path, object data)
        {
            try { Directory.CreateDirectory(SaveDir); File.WriteAllText(path, JsonUtility.ToJson(data, true)); }
            catch (Exception ex) { Debug.LogWarning($"[UI] Failed saving {path}: {ex.Message}"); }
        }
    }
}
