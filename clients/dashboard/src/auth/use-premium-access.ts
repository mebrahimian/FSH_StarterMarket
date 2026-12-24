import { useQuery } from "@tanstack/react-query";
import { useAuth } from "@/auth/use-auth";
import { getMyMarketSubscription } from "@/api/market-intelligence";

export function usePremiumAccess() {
    const { user } = useAuth();
    const isAdmin = user?.isAdmin === true;

    const { data, isLoading, isError } = useQuery({
        queryKey: ["market-intelligence", "subscription", "me"],
        queryFn: getMyMarketSubscription,
        enabled: !!user && !isAdmin,
    });

    const canAccessPremium =
        isAdmin ||
        (!isError &&
            !!data &&
            !data.isFree &&
            data.planKey === "premium" &&
            (!data.endUtc ||
                new Date(data.endUtc).getTime() > Date.now()));

    return {
    canAccessPremium,
    isChecking: !isAdmin && isLoading,};
};
