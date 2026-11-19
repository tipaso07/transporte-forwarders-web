export type TrackingLookupRequest = {
  code: string;
  password: string;
};

export type TrackingStatus = "registered" | "scheduled" | "in_transit" | "delivered" | "incident";

export type TrackingMilestone = {
  status: TrackingStatus;
  occurredAt: string;
  description: string;
};
