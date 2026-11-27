using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace GrafeqMath
{
    [DataContract]
    public sealed class PieceData
    {
        [DataMember] public string Name = "Nova peça";
        [DataMember] public string Color = "#4F46E5";
        [DataMember] public bool Visible = true;
        [DataMember] public List<string> Conditions = new List<string>();
    }
    [DataContract]
    public sealed class ProjectDocument
    {
        internal const double MinimumScale = 1e-12;
        // Leave headroom for the renderer to sample a large display at a lower resolution.
        internal const double MaximumScale = 1e7;
        internal const double MaximumCenter = 1e12;
        const long MaximumFileBytes = 2 * 1024 * 1024;
        [DataMember] public int Version = 1;
        [DataMember] public string Title = "Meu desenho";
        [DataMember] public List<PieceData> Pieces = new List<PieceData>();
        [DataMember] public double CenterX;
        [DataMember] public double CenterY = 1;
        [DataMember] public double UnitsPerPixel = 0.017;
        [DataMember] public bool Grid = true;
        [DataMember] public bool Axes = true;
        [DataMember] public bool Blend;

        public static void Validate(ProjectDocument document)
        {
            if(document == null || document.Version != 1) throw new InvalidDataException("Formato de projeto não reconhecido.");
            if(document.Pieces == null || document.Pieces.Count > 40) throw new InvalidDataException("Um projeto pode ter até 40 peças.");
            if(document.Title == null || document.Title.Length > 120) throw new InvalidDataException("Título de projeto inválido.");
            if(!ValidCenter(document.CenterX) || !ValidCenter(document.CenterY) ||
               !(document.UnitsPerPixel >= MinimumScale && document.UnitsPerPixel <= MaximumScale))
                throw new InvalidDataException("O enquadramento do projeto é inválido.");
            foreach(PieceData piece in document.Pieces)
            {
                if(piece==null || piece.Name==null || piece.Name.Length>70) throw new InvalidDataException("Nome de peça inválido.");
                if(piece.Color==null || !Regex.IsMatch(piece.Color,"^#[0-9a-fA-F]{6}$")) throw new InvalidDataException("Cor de peça inválida.");
                if(piece.Conditions==null || piece.Conditions.Count<1 || piece.Conditions.Count>16) throw new InvalidDataException("Cada peça deve ter de 1 a 16 condições.");
                foreach(string condition in piece.Conditions)
                    if(condition==null || condition.Length>1024) throw new InvalidDataException("Uma condição excede o tamanho permitido.");
                // Empty or temporarily invalid formulas are allowed in saved editing drafts.
            }
        }
        internal static bool ValidCenter(double value)
        {
            return value >= -MaximumCenter && value <= MaximumCenter;
        }
        public static ProjectDocument Load(string path)
        {
            if(new FileInfo(path).Length>MaximumFileBytes) throw new InvalidDataException("O projeto excede o limite de 2 MB.");
            using(FileStream stream=File.OpenRead(path))
            {
                ProjectDocument doc=(ProjectDocument)new DataContractJsonSerializer(typeof(ProjectDocument)).ReadObject(stream);
                Validate(doc);return doc;
            }
        }
        public static void Save(ProjectDocument doc,string path)
        {
            Validate(doc);
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(FileStream stream=File.Create(temporary))
                {
                    new DataContractJsonSerializer(typeof(ProjectDocument)).WriteObject(stream,doc);
                    if(stream.Length > MaximumFileBytes) throw new InvalidDataException("O projeto excede o limite de 2 MB.");
                }
                if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
            }
            finally { if(File.Exists(temporary))File.Delete(temporary); }
        }
    }
    public static class ExampleLibrary
    {
        public static readonly string[] Names = {"Casa por fórmulas","Circunferência","Disco preenchido","Elipse","Parábola","Reta","Retângulo","Triângulo","Coroa circular","Semicircunferência","Segmento de reta","Losango"};
        static PieceData Piece(string name,string color,params string[] conditions)
        { return new PieceData {Name=name,Color=color,Conditions=new List<string>(conditions)}; }
        public static ProjectDocument Create(string name)
        {
            ProjectDocument doc=new ProjectDocument {Title=name};
            switch(name)
            {
                case "Casa por fórmulas":
                    doc.Pieces.Add(Piece("Corpo","#C89643","-3<=x<=3","-2<=y<=1"));
                    doc.Pieces.Add(Piece("Telhado","#B95545","y>=1","y<=x+4","y<=-x+4"));
                    doc.Pieces.Add(Piece("Porta","#684D43","-0.6<=x<=0.6","-2<=y<=0"));
                    doc.Pieces.Add(Piece("Janela esquerda","#1686AC","-2.4<=x<=-1.2","-0.2<=y<=0.6"));
                    doc.Pieces.Add(Piece("Janela direita","#1686AC","1.2<=x<=2.4","-0.2<=y<=0.6")); break;
                case "Circunferência":doc.Pieces.Add(Piece(name,"#4F46E5","x^2+y^2=9"));doc.CenterY=0;break;
                case "Disco preenchido":doc.Pieces.Add(Piece(name,"#4F46E5","x^2+y^2<=9"));doc.CenterY=0;break;
                case "Elipse":doc.Pieces.Add(Piece(name,"#1686AC","x^2/16+y^2/4=1"));doc.CenterY=0;break;
                case "Parábola":doc.Pieces.Add(Piece(name,"#4F46E5","y=x^2"));doc.CenterY=2;break;
                case "Reta":doc.Pieces.Add(Piece(name,"#4F46E5","y=0.5*x+1"));break;
                case "Retângulo":doc.Pieces.Add(Piece(name,"#1686AC","-3<=x<=3","-2<=y<=2"));doc.CenterY=0;break;
                case "Triângulo":doc.Pieces.Add(Piece(name,"#19856D","y>=0","y<=x+3","y<=-x+3"));break;
                case "Coroa circular":doc.Pieces.Add(Piece(name,"#4F46E5","4<=x^2+y^2<=9"));doc.CenterY=0;break;
                case "Semicircunferência":doc.Pieces.Add(Piece(name,"#1686AC","x^2+y^2=9","y>=0"));break;
                case "Segmento de reta":doc.Pieces.Add(Piece(name,"#B95545","y=2*x+1","-1<=x<=2"));doc.CenterY=2;break;
                case "Losango":doc.Pieces.Add(Piece(name,"#19856D","|x|+|y|<=3"));doc.CenterY=0;break;
                default:doc.Pieces.Add(Piece("Minha primeira peça","#4F46E5","x^2+y^2=9"));doc.CenterY=0;break;
            }
            return doc;
        }
    }
}
