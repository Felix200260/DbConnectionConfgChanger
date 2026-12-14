namespace DbConnectionConfigChanger.Models
{
    public class ClientData
    {
        public long Id { get; set; }
        public string RemoteDbConnectionPort { get; set; }
        public string DbPort { get; set; }
        public string DbHost { get; set; }
        public string DbSid { get; set; }
        public string ClinicName { get; set; }
        
        public string Abbreviation => string.IsNullOrEmpty(DbHost) || string.IsNullOrEmpty(DbSid) 
            ? string.Empty 
            : $"{DbHost}/{DbSid}";
    }
}
