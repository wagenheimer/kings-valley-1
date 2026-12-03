using KingsValley1.Bootstrap;
internal static class NativeRoomAudit
{
    public static int Run(byte[] image,string output) { RoomCaptureExtractor.Extract(image,output,Console.WriteLine,includeReviews:true); return 0; }
}
