using SnookerClubApi.Models;

namespace SnookerClubApi.Services
{
    public interface ITableService
    {
        Task<IEnumerable<Table>> GetAllTablesAsync();
        Task<Table?> GetTableByIdAsync(int id);
        Task<Table> CreateTableAsync(Table table);
        Task<Table> UpdateTableAsync(Table table);
        Task<bool> DeleteTableAsync(int id);
        Task<bool> StartSessionAsync(int tableId, Session session);
        Task<bool> EndSessionAsync(int tableId);
        Task<bool> PauseSessionAsync(int tableId);
        Task<bool> ResumeSessionAsync(int tableId);
        Task<bool> TransferSessionAsync(int fromTableId, int toTableId);
        Task<bool> CreateReservationAsync(int tableId, Reservation reservation);
        Task<bool> CancelReservationAsync(int tableId);
    }
}
