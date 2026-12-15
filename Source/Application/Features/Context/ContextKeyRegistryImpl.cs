using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using RimMind.Application.Common.Interfaces.Abstractions;
using RimMind.Application.Common.Interfaces.Context;
using RimMind.Application.Common.Interfaces.Registry;
using RimMind.Domain.ValueObjects;

namespace RimMind.Application.Features.Context
{
    public sealed class ContextKeyRegistryImpl : IContextKeyRegistry, IOwnedRegistry
    {
        private readonly ConcurrentDictionary<string, KeyMeta> _keys = new ConcurrentDictionary<string, KeyMeta>();
        private readonly Dictionary<string, List<ContextProviderDef>> _candidates = new Dictionary<string, List<ContextProviderDef>>(StringComparer.Ordinal);
        private readonly object _mutationSync = new object();
        private readonly ILogSink? _logSink;
        private readonly ProviderCache? _providerCache;

        public ContextKeyRegistryImpl(ILogSink? logSink = null, ProviderCache? providerCache = null)
        {
            _logSink = logSink;
            _providerCache = providerCache;
        }

        public void Register(KeyMeta meta)
        {
            KeyMeta? old;
            lock (_mutationSync)
            {
                _keys.TryGetValue(meta.Key, out old);
                if (old != null)
                    meta.OverrideSource = old.OwnerMod ?? "Unknown";

                if (meta.Def is ContextProviderDef def)
                {
                    var (replaced, accepted) = AddCandidateUnlocked(def);
                    if (!accepted)
                        return;
                    if (replaced != null)
                        meta.OverrideSource = replaced.OwnerMod ?? "Unknown";
                    meta.ScenarioDefResolver = scenario => ResolveProviderForScenario(meta.Key, scenario);
                    SyncInvalidationsUnlocked(meta.Key);
                }
                else
                {
                    _candidates.Remove(meta.Key);
                    _providerCache?.UnsubscribeInvalidation(meta.Key);
                }

                _keys[meta.Key] = meta;
            }

            if (old != null)
                _logSink?.Warning($"[RimMind-Core] ContextKey '{meta.Key}' registered by '{old.OwnerMod}' " +
                    $"overwritten by '{meta.OwnerMod}'.");
        }

        public void Register(ContextProviderDef def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));

            string? replacedOwner = null;
            lock (_mutationSync)
            {
                var (replaced, accepted) = AddCandidateUnlocked(def);
                if (!accepted)
                    return;

                if (replaced != null)
                    replacedOwner = replaced.OwnerMod ?? "Unknown";

                if (_keys.TryGetValue(def.Key, out var existing))
                {
                    // Keep global provider as primary KeyMeta when available; scoped overrides attach via ScenarioDefResolver.
                    if (def.TargetScenario == null)
                    {
                        _keys[def.Key] = BuildKeyMeta(def, replacedOwner ?? existing.OwnerMod);
                    }
                    else
                    {
                        existing.ScenarioDefResolver ??= scenario => ResolveProviderForScenario(def.Key, scenario);
                    }
                }
                else
                {
                    _keys[def.Key] = BuildKeyMeta(def, replacedOwner);
                }

                SyncInvalidationsUnlocked(def.Key);
            }

            if (replacedOwner != null)
            {
                _logSink?.Warning($"[RimMind-Core] ContextKey '{def.Key}' registered by '{replacedOwner}' " +
                    $"overwritten by '{def.OwnerMod ?? "Unknown"}'.");
            }
        }

        /// <summary>
        /// Resolves the highest-priority <see cref="ContextProviderDef"/> for <paramref name="key"/>
        /// under <paramref name="scenario"/>: scenario-scoped overrides win over global defaults,
        /// with higher <see cref="ContextProviderDef.Priority"/> breaking ties.
        /// </summary>
        public ContextProviderDef? ResolveProviderForScenario(string key, string? scenario)
        {
            lock (_mutationSync)
            {
                if (!_candidates.TryGetValue(key, out var list) || list.Count == 0)
                    return _keys.TryGetValue(key, out var meta) ? meta.Def as ContextProviderDef : null;

                ContextProviderDef? bestScoped = null;
                ContextProviderDef? bestGlobal = null;
                for (int i = 0; i < list.Count; i++)
                {
                    var candidate = list[i];
                    if (candidate.TargetScenario != null)
                    {
                        if (!string.IsNullOrEmpty(scenario)
                            && string.Equals(candidate.TargetScenario, scenario, StringComparison.OrdinalIgnoreCase)
                            && (bestScoped == null || candidate.Priority >= bestScoped.Priority))
                        {
                            bestScoped = candidate;
                        }
                    }
                    else if (bestGlobal == null || candidate.Priority >= bestGlobal.Priority)
                    {
                        bestGlobal = candidate;
                    }
                }

                return bestScoped ?? bestGlobal;
            }
        }

        public bool Unregister(string key)
        {
            lock (_mutationSync)
            {
                _candidates.Remove(key);
                if (!_keys.TryRemove(key, out _))
                    return false;

                _providerCache?.UnsubscribeInvalidation(key);
                return true;
            }
        }

        public int UnregisterByOwner(string ownerModId)
        {
            if (ownerModId == null) throw new ArgumentNullException(nameof(ownerModId));
            lock (_mutationSync)
            {
                int removed = 0;

                foreach (var key in _candidates.Keys.ToList())
                {
                    var list = _candidates[key];
                    int countBefore = list.Count;
                    list.RemoveAll(c => string.Equals(c.OwnerMod ?? "Unknown", ownerModId, StringComparison.Ordinal));
                    int delta = countBefore - list.Count;
                    if (delta == 0) continue;

                    removed += delta;
                    if (list.Count == 0)
                    {
                        _candidates.Remove(key);
                        _keys.TryRemove(key, out _);
                        _providerCache?.UnsubscribeInvalidation(key);
                    }
                    else if (_keys.TryGetValue(key, out var currentMeta) && currentMeta.OwnerMod == ownerModId)
                    {
                        var fallback = list.FirstOrDefault(c => c.TargetScenario == null) ?? list[0];
                        _keys[key] = BuildKeyMeta(fallback, null);
                        SyncInvalidationsUnlocked(key);
                    }
                    else
                    {
                        SyncInvalidationsUnlocked(key);
                    }
                }

                // Also clean any non-def KeyMeta entries owned by ownerModId
                var remainingKeys = _keys.Values
                    .Where(k => k.OwnerMod == ownerModId && !_candidates.ContainsKey(k.Key))
                    .Select(k => k.Key)
                    .ToList();
                foreach (var key in remainingKeys)
                {
                    if (_keys.TryRemove(key, out _))
                    {
                        _providerCache?.UnsubscribeInvalidation(key);
                        removed++;
                    }
                }

                return removed;
            }
        }

        public IReadOnlyList<KeyMeta> GetAll()
        {
            return new List<KeyMeta>(_keys.Values);
        }

        public KeyMeta? Get(string key)
        {
            return _keys.TryGetValue(key, out var meta) ? meta : null;
        }

        public void Clear()
        {
            lock (_mutationSync)
            {
                _keys.Clear();
                _candidates.Clear();
                _providerCache?.Clear();
            }
        }

        private (ContextProviderDef? Replaced, bool Accepted) AddCandidateUnlocked(ContextProviderDef def)
        {
            if (!_candidates.TryGetValue(def.Key, out var list))
            {
                list = new List<ContextProviderDef>();
                _candidates[def.Key] = list;
            }

            int existingIdx = list.FindIndex(c =>
                string.Equals(c.TargetScenario, def.TargetScenario, StringComparison.OrdinalIgnoreCase));
            if (existingIdx >= 0)
            {
                var existing = list[existingIdx];
                if (def.Priority < existing.Priority)
                    return (null, false);

                list[existingIdx] = def;
                return (existing, true);
            }

            list.Add(def);
            return (null, true);
        }

        private void SyncInvalidationsUnlocked(string key)
        {
            if (_providerCache == null) return;
            _providerCache.UnsubscribeInvalidation(key);
            if (_candidates.TryGetValue(key, out var list))
            {
                for (int i = 0; i < list.Count; i++)
                    _providerCache.SubscribeInvalidation(list[i]);
            }
        }

        private KeyMeta BuildKeyMeta(ContextProviderDef def, string? overrideSource)
        {
            return new KeyMeta(def.Key, def.Layer, def.Priority, _ => new List<ContextEntry>(), def.OwnerMod ?? "Unknown",
                cacheScope: def.CacheScope)
            {
                Def = def,
                OverrideSource = overrideSource,
                ScenarioDefResolver = scenario => ResolveProviderForScenario(def.Key, scenario)
            };
        }
    }
}
