namespace Chat.Shared.Models;

//phan loai tin nhan: text, reply hoac forward
public enum MessageKind
{
    Text,   //tin nhan van ban thong thuong
    Reply,  //tin nhan reply
    Forward //tin nhan forward (chuyen tiep)
}