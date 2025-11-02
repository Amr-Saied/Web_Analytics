export interface MetricsSummary {
  messages: {
    published: {
      success: number;
      failed: number;
      total: number;
    };
    consumed: number;
    failed: {
      dbError: number;
      jsonError: number;
      maxRetries: number;
      unexpected: number;
      total: number;
    };
  };
  performance: {
    dbOperation: {
      avgMs: number;
      p50Ms: number;
      p95Ms: number;
      p99Ms: number;
      count: number;
    };
    messageProcessing: {
      avgMs: number;
      p50Ms: number;
      p95Ms: number;
      p99Ms: number;
      count: number;
    };
  };
  timestamp: string;
}

