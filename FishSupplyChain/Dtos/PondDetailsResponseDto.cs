namespace FishSupplyChain.Dtos
{
    public class PondDetailsResponseDto
    {
        public string PondName { get; set; }
        public string Species { get; set; }
        public int NumberOfFish { get; set; }
        public double? SizeInSquareMeters { get; set; }

        public string FarmName { get; set; }
        public string FarmLocation { get; set; }
    }

}
