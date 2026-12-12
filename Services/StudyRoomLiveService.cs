using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using AnkuFocus.Models;
using AnkuFocus.Models.DTOs;

namespace AnkuFocus.Services
{
    // Tüm çalışma odalarının canlı katılımcılarını ve ortak sayaç durumlarını bellekte tutan servis
    public class StudyRoomLiveService
    {
        // Polling sinyali 12 saniyeden uzun süre gelmeyen kullanıcı odadan çıkmış sayılır
        private static readonly TimeSpan ParticipantTimeout = TimeSpan.FromSeconds(12);

        private readonly ConcurrentDictionary<int, RoomRuntimeState> _rooms = new();

        private sealed class ParticipantEntry
        {
            public int UserId { get; set; }
            public string UserName { get; set; } = "";
            public string FullName { get; set; } = "";
            public string Department { get; set; } = "";
            public DateTime LastSeenUtc { get; set; }
        }

        private sealed class RoomRuntimeState
        {
            public object SyncLock { get; } = new();
            public Dictionary<int, ParticipantEntry> Participants { get; } = new();
            public string RoomType { get; set; } = "Pomodoro";
            public string Phase { get; set; } = "Work";
            public bool IsRunning { get; set; }
            public int WorkMinutes { get; set; } = 25;
            public int BreakMinutes { get; set; } = 5;
            public int StoredSeconds { get; set; } = 25 * 60;
            public DateTime? StartedAtUtc { get; set; }
            public string? LastActionBy { get; set; }
            public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        }

        // Her polling isteğinde kullanıcının "hala odadayım" sinyalini (heartbeat) günceller ve güncel durumu döner
        public (RoomLiveStatusDto? Status, string? Error) HeartbeatAndGetStatus(StudyRoom room, User currentUser)
        {
            var state = GetOrCreateState(room);
            var now = DateTime.UtcNow;

            lock (state.SyncLock)
            {
                RemoveInactiveParticipants(state, now);

                if (!state.Participants.ContainsKey(currentUser.Id) &&
                    state.Participants.Count >= room.MaxParticipants)
                {
                    return (null, "Bu çalışma odası maksimum katılımcı kapasitesine ulaştı.");
                }

                UpsertParticipant(state, currentUser, now);
                SyncTimerState(state, now);

                return (BuildStatusDto(room, state, currentUser.Id), null);
            }
        }

        // Başlat, Duraklat, Sıfırla, Faz Değiştir ve Süre Ayarla komutlarını uygular
        public (RoomLiveStatusDto? Status, string? Error) ApplyTimerAction(
            StudyRoom room,
            User currentUser,
            RoomTimerActionDto actionDto)
        {
            var state = GetOrCreateState(room);
            var now = DateTime.UtcNow;

            lock (state.SyncLock)
            {
                RemoveInactiveParticipants(state, now);

                if (!state.Participants.ContainsKey(currentUser.Id) &&
                    state.Participants.Count >= room.MaxParticipants)
                {
                    return (null, "Bu çalışma odası maksimum katılımcı kapasitesine ulaştı.");
                }

                UpsertParticipant(state, currentUser, now);
                SyncTimerState(state, now);

                var action = (actionDto.Action ?? "").Trim().ToLowerInvariant();
                var actorName = !string.IsNullOrWhiteSpace(currentUser.FullName)
                    ? currentUser.FullName
                    : (currentUser.UserName ?? "Öğrenci");

                switch (action)
                {
                    case "start":
                        if (!state.IsRunning)
                        {
                            if (state.RoomType == "Pomodoro" && state.StoredSeconds <= 0)
                            {
                                state.StoredSeconds = GetPhaseDurationSeconds(state);
                            }

                            state.IsRunning = true;
                            state.StartedAtUtc = now;
                        }
                        break;

                    case "pause":
                        state.IsRunning = false;
                        state.StartedAtUtc = null;
                        break;

                    case "reset":
                        state.IsRunning = false;
                        state.StartedAtUtc = null;
                        state.StoredSeconds = state.RoomType == "Timer"
                            ? 0
                            : GetPhaseDurationSeconds(state);
                        break;

                    case "switchphase":
                        if (state.RoomType != "Pomodoro")
                        {
                            return (null, "Faz değiştirme yalnızca Pomodoro odalarında kullanılabilir.");
                        }

                        state.IsRunning = false;
                        state.StartedAtUtc = null;
                        state.Phase = state.Phase == "Work" ? "Break" : "Work";
                        state.StoredSeconds = GetPhaseDurationSeconds(state);
                        break;

                    case "configure":
                        if (state.RoomType != "Pomodoro")
                        {
                            return (null, "Süre ayarı yalnızca Pomodoro odalarında kullanılabilir.");
                        }

                        if (actionDto.WorkMinutes.HasValue)
                        {
                            state.WorkMinutes = actionDto.WorkMinutes.Value;
                        }

                        if (actionDto.BreakMinutes.HasValue)
                        {
                            state.BreakMinutes = actionDto.BreakMinutes.Value;
                        }

                        state.IsRunning = false;
                        state.StartedAtUtc = null;
                        state.StoredSeconds = GetPhaseDurationSeconds(state);
                        break;

                    default:
                        return (null, "Geçersiz sayaç komutu.");
                }

                state.LastActionBy = actorName;
                state.UpdatedAtUtc = now;

                return (BuildStatusDto(room, state, currentUser.Id), null);
            }
        }

        // Kullanıcı odadan çıktığında veya sekmeyi kapattığında listeden hemen düşürür
        public void LeaveRoom(int roomId, int userId)
        {
            if (!_rooms.TryGetValue(roomId, out var state))
            {
                return;
            }

            lock (state.SyncLock)
            {
                state.Participants.Remove(userId);
            }
        }

        private RoomRuntimeState GetOrCreateState(StudyRoom room)
        {
            return _rooms.GetOrAdd(room.Id, _ => new RoomRuntimeState
            {
                RoomType = room.RoomType,
                Phase = "Work",
                IsRunning = false,
                WorkMinutes = 25,
                BreakMinutes = 5,
                StoredSeconds = room.RoomType == "Timer" ? 0 : 25 * 60,
                UpdatedAtUtc = DateTime.UtcNow
            });
        }

        private static void RemoveInactiveParticipants(RoomRuntimeState state, DateTime now)
        {
            var expiredIds = state.Participants
                .Where(kvp => now - kvp.Value.LastSeenUtc > ParticipantTimeout)
                .Select(kvp => kvp.Key)
                .ToList();

            foreach (var id in expiredIds)
            {
                state.Participants.Remove(id);
            }
        }

        private static void UpsertParticipant(RoomRuntimeState state, User user, DateTime now)
        {
            state.Participants[user.Id] = new ParticipantEntry
            {
                UserId = user.Id,
                UserName = user.UserName ?? "",
                FullName = !string.IsNullOrWhiteSpace(user.FullName)
                    ? user.FullName
                    : (user.UserName ?? "Öğrenci"),
                Department = user.Department ?? "",
                LastSeenUtc = now
            };
        }

        // Gerçek sunucu saati farkına göre sayacı günceller; istemci saatinden bağımsız sapmasız senkronizasyon sağlar
        private static void SyncTimerState(RoomRuntimeState state, DateTime now)
        {
            if (!state.IsRunning || !state.StartedAtUtc.HasValue)
            {
                return;
            }

            var elapsedSeconds = (int)Math.Max(0, (now - state.StartedAtUtc.Value).TotalSeconds);
            if (elapsedSeconds <= 0)
            {
                return;
            }

            if (state.RoomType == "Timer")
            {
                state.StoredSeconds += elapsedSeconds;
                state.StartedAtUtc = state.StartedAtUtc.Value.AddSeconds(elapsedSeconds);
            }
            else
            {
                var remaining = state.StoredSeconds - elapsedSeconds;
                if (remaining <= 0)
                {
                    state.StoredSeconds = 0;
                    state.IsRunning = false;
                    state.StartedAtUtc = null;
                    state.UpdatedAtUtc = now;
                }
                else
                {
                    state.StoredSeconds = remaining;
                    state.StartedAtUtc = state.StartedAtUtc.Value.AddSeconds(elapsedSeconds);
                }
            }
        }

        private static int GetPhaseDurationSeconds(RoomRuntimeState state)
        {
            return (state.Phase == "Break" ? state.BreakMinutes : state.WorkMinutes) * 60;
        }

        private static RoomLiveStatusDto BuildStatusDto(StudyRoom room, RoomRuntimeState state, int currentUserId)
        {
            var participants = state.Participants.Values
                .OrderByDescending(p => p.UserId == room.CreatorId)
                .ThenBy(p => p.FullName)
                .Select(p => new RoomParticipantDto
                {
                    UserId = p.UserId,
                    UserName = p.UserName,
                    FullName = p.FullName,
                    Department = p.Department,
                    IsCreator = p.UserId == room.CreatorId,
                    IsCurrentUser = p.UserId == currentUserId
                })
                .ToList();

            return new RoomLiveStatusDto
            {
                RoomId = room.Id,
                RoomName = room.Name,
                MaxParticipants = room.MaxParticipants,
                ActiveCount = participants.Count,
                Participants = participants,
                Timer = new RoomTimerStateDto
                {
                    RoomType = state.RoomType,
                    Phase = state.Phase,
                    IsRunning = state.IsRunning,
                    WorkMinutes = state.WorkMinutes,
                    BreakMinutes = state.BreakMinutes,
                    CurrentSeconds = Math.Max(0, state.StoredSeconds),
                    LastActionBy = state.LastActionBy,
                    UpdatedAtUtc = state.UpdatedAtUtc
                }
            };
        }
    }
}