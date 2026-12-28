using SnookerClubApi.Models;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services
{
    public class ReservationService : IReservationService
    {
        private readonly IReservationRepository _reservationRepository;

        public ReservationService(IReservationRepository reservationRepository)
        {
            _reservationRepository = reservationRepository;
        }

        public async Task<IEnumerable<Reservation>> GetAllReservationsAsync()
        {
            return await _reservationRepository.GetAllAsync();
        }

        public async Task<Reservation?> GetReservationByIdAsync(int id)
        {
            return await _reservationRepository.GetByIdAsync(id);
        }

        public async Task<Reservation> CreateReservationAsync(Reservation reservation)
        {
            return await _reservationRepository.CreateAsync(reservation);
        }

        public async Task<Reservation> UpdateReservationAsync(Reservation reservation)
        {
            return await _reservationRepository.UpdateAsync(reservation);
        }

        public async Task<bool> DeleteReservationAsync(int id)
        {
            return await _reservationRepository.DeleteAsync(id);
        }
    }
}
