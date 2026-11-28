

namespace OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

public sealed record ProofDownload(Stream Content, string ContentType, string DownloadName);
