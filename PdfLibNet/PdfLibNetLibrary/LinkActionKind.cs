namespace PdfLibNetLibrary
{
    public enum LinkActionKind
    {
        actionGoTo,         // go to destination
        actionGoToR,            // go to destination in new file
        actionLaunch,           // launch app (or open document)
        actionURI,          // URI
        actionNamed,            // named action
        actionMovie,            // movie action
        actionUnknown           // anything else
    }
}